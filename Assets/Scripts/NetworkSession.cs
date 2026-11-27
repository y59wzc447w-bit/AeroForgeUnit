using System;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace AeroForge
{
    /// <summary>Direct-IP multiplayer session manager. Host listens on UDP port 7777.</summary>
    public sealed class NetworkSession : MonoBehaviour
    {
        public const ushort Port = 7777;
        public static NetworkSession Instance { get; private set; }

        public NetworkManager Manager { get; private set; }
        public GameObject PropPrefab { get; private set; }
        public string Status { get; private set; } = "Не подключено";
        public bool IsOnline => Manager != null && Manager.IsListening;
        public int PlayerCount => IsOnline ? NetworkPlayerAvatar.ActivePlayerCount : 0;

        private GameBootstrap bootstrap;
        private UnityTransport transport;
        private GameObject playerPrefab;
        private bool notifiedConnected;
        private string hostAddress = string.Empty;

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
                ProtocolVersion = 1,
                ConnectionApproval = false,
                ForceSamePrefabs = false
            };
            Manager.AddNetworkPrefab(PropPrefab);
            Manager.OnClientConnectedCallback += OnClientConnected;
            Manager.OnClientDisconnectCallback += OnClientDisconnected;
        }

        private static void SetStablePrefabHash(NetworkObject networkObject, uint hash)
        {
            // Runtime-created prefabs need the same prefab hash on every peer.
            FieldInfo field = typeof(NetworkObject).GetField(
                "GlobalObjectIdHash", BindingFlags.NonPublic | BindingFlags.Instance);
            if (field == null)
                throw new MissingFieldException("NetworkObject.GlobalObjectIdHash was not found");
            field.SetValue(networkObject, hash);
        }

        public bool StartHost(GameBootstrap owner)
        {
            bootstrap = owner;
            Status = "Запуск комнаты...";
            transport.SetConnectionData("127.0.0.1", Port, "0.0.0.0");

            if (!Manager.StartHost())
            {
                Status = "Не удалось создать комнату";
                return false;
            }

            hostAddress = GetLocalIPv4();
            Status = "Комната создана. IP: " + hostAddress + "  •  UDP " + Port;
            NotifyConnected();
            return true;
        }

        public bool StartClient(string hostAddress, GameBootstrap owner)
        {
            bootstrap = owner;
            if (string.IsNullOrWhiteSpace(hostAddress))
            {
                Status = "Введи IP-адрес хоста";
                return false;
            }

            if (!IPAddress.TryParse(hostAddress.Trim(), out IPAddress parsed) ||
                parsed.AddressFamily != AddressFamily.InterNetwork)
            {
                Status = "Нужен корректный IPv4-адрес, например 192.168.1.10";
                return false;
            }

            Status = "Подключение к " + parsed + ":" + Port + "...";
            transport.SetConnectionData(parsed.ToString(), Port);

            if (!Manager.StartClient())
            {
                Status = "Не удалось начать подключение";
                return false;
            }
            return true;
        }

        private void OnClientConnected(ulong clientId)
        {
            if (Manager != null && clientId == Manager.LocalClientId)
            {
                Status = "Подключено к комнате";
                NotifyConnected();
            }
            else if (Manager != null && Manager.IsServer)
            {
                Status = "Комната: " + hostAddress + "  •  Игроков: " + Manager.ConnectedClients.Count;
            }
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (Manager == null) return;

            if (clientId == Manager.LocalClientId && !notifiedConnected)
            {
                Status = "Не удалось подключиться. Проверь IP, порт и брандмауэр";
                if (bootstrap != null) bootstrap.OnNetworkConnectionFailed(Status);
            }
            else if (Manager.IsServer)
            {
                Status = "Комната: " + hostAddress + "  •  Игроков: " + Manager.ConnectedClients.Count;
            }
        }

        private void NotifyConnected()
        {
            if (notifiedConnected) return;
            notifiedConnected = true;
            if (bootstrap != null) bootstrap.OnNetworkConnected();
        }

        public static string GetLocalIPv4()
        {
            try
            {
                string fallback = null;
                foreach (IPAddress address in Dns.GetHostAddresses(Dns.GetHostName()))
                {
                    if (address.AddressFamily != AddressFamily.InterNetwork ||
                        IPAddress.IsLoopback(address))
                        continue;

                    byte[] octets = address.GetAddressBytes();
                    bool privateAddress = octets[0] == 10 ||
                        (octets[0] == 192 && octets[1] == 168) ||
                        (octets[0] == 172 && octets[1] >= 16 && octets[1] <= 31);
                    if (privateAddress) return address.ToString();
                    if (fallback == null) fallback = address.ToString();
                }

                if (fallback != null) return fallback;
            }
            catch { }

            return "127.0.0.1";
        }

        public void Disconnect()
        {
            if (Manager != null && Manager.IsListening)
                Manager.Shutdown();

            Status = "Отключено";
            notifiedConnected = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}