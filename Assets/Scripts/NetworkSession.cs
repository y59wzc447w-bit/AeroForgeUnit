using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace AeroForge
{
    /// <summary>
    /// Public lobby browser backed by Unity Lobby and cross-network connections via Unity Relay.
    /// </summary>
    public sealed class NetworkSession : MonoBehaviour
    {
        private const int MaxPlayers = 8;
        private const string RelayCodeKey = "RelayJoinCode";
        private const string VersionKey = "GameVersion";
        private const string GameVersion = "0.6.31";
        private const float LobbyHeartbeatSeconds = 15f;

        public static NetworkSession Instance { get; private set; }

        public NetworkManager Manager { get; private set; }
        public GameObject PropPrefab { get; private set; }
        public string Status { get; private set; } = "Не подключено";
        public bool IsOnline => Manager != null && Manager.IsListening;
        public int PlayerCount => IsOnline ? NetworkPlayerAvatar.ActivePlayerCount : 0;
        public bool ServicesReady { get; private set; }
        public bool IsBusy { get; private set; }
        public IReadOnlyList<Lobby> PublicLobbies => publicLobbies;
        public Lobby CurrentLobby { get; private set; }

        private readonly List<Lobby> publicLobbies = new List<Lobby>();
        private GameBootstrap bootstrap;
        private UnityTransport transport;
        private GameObject playerPrefab;
        private bool notifiedConnected;
        private bool heartbeatActive;
        private bool queryInProgress;
        private Task servicesInitializationTask;

        public static NetworkSession Create(GameBootstrap owner)
        {
            if (Instance != null)
            {
                Instance.bootstrap = owner;
                return Instance;
            }

            GameObject root = new GameObject("AeroForge Network Session");
            DontDestroyOnLoad(root);
            Instance = root.AddComponent<NetworkSession>();
            Instance.bootstrap = owner;
            Instance.Configure();
            return Instance;
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
        }

        private void Configure()
        {
            Manager = gameObject.AddComponent<NetworkManager>();
            Manager.RunInBackground = true;
            transport = gameObject.AddComponent<UnityTransport>();

            playerPrefab = new GameObject("AeroForge Network Player Prefab");
            playerPrefab.hideFlags = HideFlags.HideInHierarchy;
            NetworkObject playerNetworkObject = playerPrefab.AddComponent<NetworkObject>();
            SetStablePrefabHash(playerNetworkObject, 0xAF010001u);
            DontDestroyOnLoad(playerPrefab);
            ClientNetworkTransform playerTransform = playerPrefab.AddComponent<ClientNetworkTransform>();
            playerTransform.SyncScaleX = true;
            playerTransform.SyncScaleY = true;
            playerTransform.SyncScaleZ = true;
            playerPrefab.AddComponent<NetworkPlayerAvatar>();

            PropPrefab = new GameObject("AeroForge Shared Prop Prefab");
            PropPrefab.hideFlags = HideFlags.HideInHierarchy;
            NetworkObject propNetworkObject = PropPrefab.AddComponent<NetworkObject>();
            SetStablePrefabHash(propNetworkObject, 0xAF010002u);
            DontDestroyOnLoad(PropPrefab);
            ClientNetworkTransform propTransform = PropPrefab.AddComponent<ClientNetworkTransform>();
            propTransform.SyncScaleX = true;
            propTransform.SyncScaleY = true;
            propTransform.SyncScaleZ = true;
            PropPrefab.AddComponent<NetworkedProp>();

            Manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                PlayerPrefab = playerPrefab,
                TickRate = 30,
                ProtocolVersion = 4,
                ConnectionApproval = false,
                ForceSamePrefabs = false
            };
            Manager.AddNetworkPrefab(PropPrefab);
            Manager.OnClientConnectedCallback += OnClientConnected;
            Manager.OnClientDisconnectCallback += OnClientDisconnected;
        }

        private static void SetStablePrefabHash(NetworkObject networkObject, uint hash)
        {
            // Runtime-created network prefabs need an identical hash on every peer.
            FieldInfo field = typeof(NetworkObject).GetField(
                "GlobalObjectIdHash", BindingFlags.NonPublic | BindingFlags.Instance);
            if (field == null)
                throw new MissingFieldException("NetworkObject.GlobalObjectIdHash was not found");
            field.SetValue(networkObject, hash);
        }

        public async void InitializeLobbyBrowser(GameBootstrap owner)
        {
            bootstrap = owner;
            try
            {
                await EnsureServicesAsync();
                Status = "Онлайн-службы готовы. Загружаю открытые комнаты...";
                await RefreshPublicLobbiesInternalAsync();
            }
            catch (Exception exception)
            {
                SetServiceError("Не удалось подключиться к Unity Lobby", exception);
            }
        }

        private async Task EnsureServicesAsync()
        {
            if (ServicesReady) return;

            if (servicesInitializationTask == null)
                servicesInitializationTask = InitializeServicesCoreAsync();

            try
            {
                await servicesInitializationTask;
            }
            catch
            {
                servicesInitializationTask = null;
                throw;
            }
        }

        private async Task InitializeServicesCoreAsync()
        {
            Status = "Подключение к Unity Services...";
            if (string.IsNullOrWhiteSpace(Application.cloudProjectId))
                throw new InvalidOperationException(
                    "Не указан Unity Cloud Project ID. Привяжи проект через Unity Project Settings → Services и собери игру заново.");

            if (UnityServices.State == ServicesInitializationState.Initializing)
            {
                while (UnityServices.State == ServicesInitializationState.Initializing)
                    await Task.Delay(100);
            }

            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

            ServicesReady = true;
        }

        public async void RefreshPublicLobbiesAsync()
        {
            if (IsBusy || queryInProgress) return;
            IsBusy = true;
            try
            {
                await EnsureServicesAsync();
                await RefreshPublicLobbiesInternalAsync();
            }
            catch (Exception exception)
            {
                SetServiceError("Не удалось обновить список комнат", exception);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task RefreshPublicLobbiesInternalAsync()
        {
            if (queryInProgress) return;
            queryInProgress = true;
            try
            {
                Status = "Поиск открытых комнат...";
                QueryLobbiesOptions options = new QueryLobbiesOptions
                {
                    Count = 25,
                    Filters = new List<QueryFilter>
                    {
                        new QueryFilter(
                            QueryFilter.FieldOptions.AvailableSlots,
                            "0",
                            QueryFilter.OpOptions.GT)
                    }
                };

                QueryResponse response = await LobbyService.Instance.QueryLobbiesAsync(options);
                publicLobbies.Clear();
                if (response != null && response.Results != null)
                    publicLobbies.AddRange(response.Results);

                Status = publicLobbies.Count == 0
                    ? "Открытых комнат пока нет. Создай свою!"
                    : "Найдено комнат: " + publicLobbies.Count;
            }
            finally
            {
                queryInProgress = false;
            }
        }

        public async void CreatePublicLobbyAsync(string lobbyName, GameBootstrap owner)
        {
            bootstrap = owner;
            if (IsBusy || IsOnline) return;

            IsBusy = true;
            try
            {
                await EnsureServicesAsync();
                Status = "Создаю Relay-комнату...";

                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);
                string relayJoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

                transport.SetHostRelayData(
                    allocation.RelayServer.IpV4,
                    (ushort)allocation.RelayServer.Port,
                    allocation.AllocationIdBytes,
                    allocation.Key,
                    allocation.ConnectionData,
                    false);

                string cleanName = string.IsNullOrWhiteSpace(lobbyName)
                    ? "AeroForge Room" : lobbyName.Trim();
                if (cleanName.Length > 48) cleanName = cleanName.Substring(0, 48);

                CreateLobbyOptions options = new CreateLobbyOptions
                {
                    IsPrivate = false,
                    Player = CreateLocalPlayer(),
                    Data = new Dictionary<string, DataObject>
                    {
                        { RelayCodeKey, new DataObject(DataObject.VisibilityOptions.Public, relayJoinCode) },
                        { VersionKey, new DataObject(DataObject.VisibilityOptions.Public, GameVersion) }
                    }
                };

                CurrentLobby = await LobbyService.Instance.CreateLobbyAsync(cleanName, MaxPlayers, options);
                if (!Manager.StartHost())
                {
                    await LobbyService.Instance.DeleteLobbyAsync(CurrentLobby.Id);
                    CurrentLobby = null;
                    Status = "Unity Relay создал комнату, но не удалось запустить хост";
                    return;
                }

                Status = "Открытая комната «" + CurrentLobby.Name + "» опубликована";
                StartLobbyHeartbeat(CurrentLobby.Id);
                NotifyConnected();
                await RefreshPublicLobbiesInternalAsync();
            }
            catch (Exception exception)
            {
                SetServiceError("Не удалось создать открытую комнату", exception);
                await CleanupLobbyAfterFailedStartAsync();
            }
            finally
            {
                IsBusy = false;
            }
        }

        public async void JoinPublicLobbyAsync(string lobbyId, GameBootstrap owner)
        {
            bootstrap = owner;
            if (IsBusy || IsOnline || string.IsNullOrWhiteSpace(lobbyId)) return;

            IsBusy = true;
            try
            {
                await EnsureServicesAsync();
                Status = "Вхожу в комнату...";

                JoinLobbyByIdOptions joinOptions = new JoinLobbyByIdOptions
                {
                    Player = CreateLocalPlayer()
                };
                CurrentLobby = await LobbyService.Instance.JoinLobbyByIdAsync(lobbyId, joinOptions);

                if (CurrentLobby.Data == null ||
                    !CurrentLobby.Data.TryGetValue(RelayCodeKey, out DataObject relayData) ||
                    string.IsNullOrWhiteSpace(relayData.Value))
                    throw new InvalidOperationException("В комнате отсутствует код Unity Relay.");

                JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(relayData.Value);
                transport.SetClientRelayData(
                    allocation.RelayServer.IpV4,
                    (ushort)allocation.RelayServer.Port,
                    allocation.AllocationIdBytes,
                    allocation.Key,
                    allocation.ConnectionData,
                    allocation.HostConnectionData,
                    false);

                if (!Manager.StartClient())
                    throw new InvalidOperationException("Не удалось запустить сетевого клиента.");

                Status = "Подключаюсь к «" + CurrentLobby.Name + "»...";
            }
            catch (Exception exception)
            {
                SetServiceError("Не удалось подключиться к комнате", exception);
                await CleanupLobbyAfterFailedStartAsync();
            }
            finally
            {
                IsBusy = false;
            }
        }

        private Player CreateLocalPlayer()
        {
            string playerId = AuthenticationService.Instance.PlayerId;
            string suffix = playerId.Length > 4
                ? playerId.Substring(playerId.Length - 4)
                : playerId;
            string displayName = "Pilot-" + suffix;

            Dictionary<string, PlayerDataObject> data =
                new Dictionary<string, PlayerDataObject>
                {
                    {
                        "PlayerName",
                        new PlayerDataObject(PlayerDataObject.VisibilityOptions.Public, displayName)
                    }
                };

            return new Player(id: playerId, data: data);
        }

        private void StartLobbyHeartbeat(string lobbyId)
        {
            heartbeatActive = true;
            HeartbeatLobbyAsync(lobbyId);
        }

        private async void HeartbeatLobbyAsync(string lobbyId)
        {
            while (heartbeatActive && CurrentLobby != null &&
                   CurrentLobby.Id == lobbyId && Manager != null && Manager.IsHost)
            {
                await Task.Delay(TimeSpan.FromSeconds(LobbyHeartbeatSeconds));
                if (!heartbeatActive || CurrentLobby == null || CurrentLobby.Id != lobbyId ||
                    Manager == null || !Manager.IsHost)
                    break;

                try
                {
                    await LobbyService.Instance.SendHeartbeatPingAsync(lobbyId);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("AeroForge lobby heartbeat failed: " + exception.Message);
                }
            }
        }

        private async Task CleanupLobbyAfterFailedStartAsync()
        {
            heartbeatActive = false;
            if (CurrentLobby == null || !ServicesReady) return;

            string lobbyId = CurrentLobby.Id;
            Lobby lobby = CurrentLobby;
            CurrentLobby = null;

            try
            {
                if (lobby.HostId == AuthenticationService.Instance.PlayerId)
                    await LobbyService.Instance.DeleteLobbyAsync(lobbyId);
                else
                    await LobbyService.Instance.RemovePlayerAsync(
                        lobbyId, AuthenticationService.Instance.PlayerId);
            }
            catch (Exception cleanupException)
            {
                Debug.LogWarning("Could not clean up failed lobby: " + cleanupException.Message);
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            if (Manager != null && clientId == Manager.LocalClientId)
            {
                Status = CurrentLobby != null
                    ? "В комнате «" + CurrentLobby.Name + "»"
                    : "Подключено к комнате";
                NotifyConnected();
            }
            else if (Manager != null && Manager.IsServer)
            {
                Status = "Игрок подключился. Игроков: " + Manager.ConnectedClients.Count;
            }
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (Manager == null) return;

            if (clientId == Manager.LocalClientId && !notifiedConnected)
            {
                Status = "Не удалось подключиться к сетевой комнате. Проверь интернет и доступность комнаты.";
                if (bootstrap != null) bootstrap.OnNetworkConnectionFailed(Status);
                CleanupLobbyAfterFailedStartAsync();
            }
            else if (Manager.IsServer)
            {
                Status = "Игрок отключился. Игроков: " + Manager.ConnectedClients.Count;
            }
        }

        private void NotifyConnected()
        {
            if (notifiedConnected) return;
            notifiedConnected = true;
            if (bootstrap != null) bootstrap.OnNetworkConnected();
        }

        private void SetServiceError(string prefix, Exception exception)
        {
            Debug.LogException(exception);

            List<string> messages = new List<string>();
            for (Exception current = exception; current != null; current = current.InnerException)
            {
                string message = current.Message;
                if (!string.IsNullOrWhiteSpace(message) && !messages.Contains(message))
                    messages.Add(message.Trim());
            }

            string details = messages.Count > 0
                ? string.Join(" → ", messages.ToArray())
                : "Причина не указана";
            if (details.Length > 260)
                details = details.Substring(0, 257) + "...";

            Status = prefix + ": " + details;
            if (bootstrap != null) bootstrap.OnNetworkConnectionFailed(Status);
        }

        public async void Disconnect()
        {
            heartbeatActive = false;
            Lobby lobby = CurrentLobby;
            CurrentLobby = null;

            if (Manager != null && Manager.IsListening)
                Manager.Shutdown();

            notifiedConnected = false;

            if (lobby != null && ServicesReady)
            {
                try
                {
                    if (lobby.HostId == AuthenticationService.Instance.PlayerId)
                        await LobbyService.Instance.DeleteLobbyAsync(lobby.Id);
                    else
                        await LobbyService.Instance.RemovePlayerAsync(
                            lobby.Id, AuthenticationService.Instance.PlayerId);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Could not leave AeroForge lobby: " + exception.Message);
                }
            }

            Status = "Отключено от комнаты";
        }

        private async void OnApplicationQuit()
        {
            heartbeatActive = false;
            Lobby lobby = CurrentLobby;
            if (lobby == null || !ServicesReady) return;

            try
            {
                if (lobby.HostId == AuthenticationService.Instance.PlayerId)
                    await LobbyService.Instance.DeleteLobbyAsync(lobby.Id);
                else
                    await LobbyService.Instance.RemovePlayerAsync(
                        lobby.Id, AuthenticationService.Instance.PlayerId);
            }
            catch { }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}