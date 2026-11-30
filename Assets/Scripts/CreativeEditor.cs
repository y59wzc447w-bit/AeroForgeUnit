using System;
using System.Collections.Generic;
using UnityEngine;

namespace AeroForge
{
    [Serializable]
    internal sealed class CreativeObjectData
    {
        public int primitive;
        public string objectName;
        public Vector3 position;
        public Vector3 rotation;
        public Vector3 scale;
        public Color color;
    }

    [Serializable]
    internal sealed class CreativeSceneData
    {
        public List<CreativeObjectData> objects = new List<CreativeObjectData>();
    }

    /// <summary>Free-form 3D sandbox editor for building scenes from primitives.</summary>
    public sealed class CreativeEditor : MonoBehaviour
    {
        private const string SaveKey = "AeroForge_CreativeScene_v1";
        private const float PanelWidth = 315f;

        private readonly List<GameObject> objects = new List<GameObject>();
        private readonly Dictionary<GameObject, PrimitiveType> primitiveTypes = new Dictionary<GameObject, PrimitiveType>();
        private readonly Color[] palette =
        {
            new Color(0.12f, 0.55f, 0.88f),
            new Color(0.92f, 0.28f, 0.18f),
            new Color(0.20f, 0.72f, 0.39f),
            new Color(0.96f, 0.72f, 0.16f),
            new Color(0.68f, 0.38f, 0.88f),
            new Color(0.88f, 0.90f, 0.94f),
            new Color(0.12f, 0.15f, 0.20f),
            new Color(0.12f, 0.78f, 0.76f)
        };

        private Camera editorCamera;
        private GameObject selected;
        private Vector2 panelScroll;
        private Vector3 orbitPivot = new Vector3(0f, 1f, 0f);
        private float orbitDistance = 19f;
        private float orbitYaw = -35f;
        private float orbitPitch = 27f;
        private bool physicsEnabled;
        private const float LinkDistance = 2.15f;
        private bool draggingObject;
        private int dragFingerId = -1;
        private Vector3 dragOffset;
        private string statusMessage = "Выбери форму слева, чтобы начать";
        private GUIStyle panelStyle;
        private GUIStyle headingStyle;
        private GUIStyle smallStyle;
        private GUIStyle buttonStyle;
        private GUIStyle selectedStyle;
        private Texture2D buttonTexture;
        private Texture2D buttonHoverTexture;

        public void Initialize(Camera cameraToUse)
        {
            editorCamera = cameraToUse;
            UpdateEditorCamera();
        }

        private void Update()
        {
            if (editorCamera == null) return;
            SyncNetworkObjects();
            for (int i = objects.Count - 1; i >= 0; i--)
            {
                if (objects[i] == null)
                {
                    objects.RemoveAt(i);
                }
            }
            GameBootstrap bootstrap = GetComponent<GameBootstrap>();
            if (bootstrap != null && bootstrap.IsPlacingAdminItem)
            {
                HandleCameraControls();
                return;
            }

            HandleMouseSelectionAndDrag();
            HandleCameraControls();
            HandleTransformShortcuts();
        }

                private void HandleMouseSelectionAndDrag()
        {
            if (Application.isMobilePlatform)
            {
                if (Input.touchCount >= 2)
                {
                    draggingObject = false;
                    dragFingerId = -1;
                    return;
                }

                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    bool overPanel = IsScreenPointOverEditorUi(touch.position);
                    if (touch.phase == TouchPhase.Began && !overPanel)
                    {
                        Ray touchRay = editorCamera.ScreenPointToRay(touch.position);
                        RaycastHit touchHit;
                        if (Physics.Raycast(touchRay, out touchHit, 1000f))
                        {
                            NetworkedProp net = touchHit.collider.GetComponentInParent<NetworkedProp>();
                            GameObject hitObject = net != null ? net.gameObject : touchHit.collider.gameObject;
                            if (objects.Contains(hitObject))
                            {
                                Select(hitObject);
                                draggingObject = true;
                                dragFingerId = touch.fingerId;
                                Plane plane = new Plane(Vector3.up,
                                    new Vector3(0f, selected.transform.position.y, 0f));
                                float distance;
                                if (plane.Raycast(touchRay, out distance))
                                    dragOffset = selected.transform.position - touchRay.GetPoint(distance);
                            }
                            else
                            {
                                Select(null);
                                draggingObject = false;
                                dragFingerId = -1;
                            }
                        }
                    }

                    if (touch.fingerId == dragFingerId && selected != null)
                    {
                        if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                        {
                            draggingObject = false;
                            dragFingerId = -1;
                        }
                        else if (touch.phase == TouchPhase.Moved && !overPanel)
                        {
                            Ray touchRay = editorCamera.ScreenPointToRay(touch.position);
                            Plane plane = new Plane(Vector3.up,
                                new Vector3(0f, selected.transform.position.y, 0f));
                            float distance;
                            if (plane.Raycast(touchRay, out distance))
                            {
                                Vector3 point = touchRay.GetPoint(distance) + dragOffset;
                                selected.transform.position = new Vector3(
                                    point.x, selected.transform.position.y, point.z);
                            }
                        }
                    }
                }
                return;
            }

            Vector3 mouse = Input.mousePosition;
            bool overPanel = IsPointerOverEditorUi();
            if (Input.GetMouseButtonDown(0) && !overPanel)
            {
                Ray ray = editorCamera.ScreenPointToRay(mouse);
                RaycastHit hit;
                if (Physics.Raycast(ray, out hit, 1000f))
                {
                    NetworkedProp networkProp = hit.collider.GetComponentInParent<NetworkedProp>();
                    GameObject hitObject = networkProp != null ? networkProp.gameObject : hit.collider.gameObject;
                    if (objects.Contains(hitObject))
                    {
                        Select(hitObject);
                        draggingObject = true;
                        Plane plane = new Plane(Vector3.up,
                            new Vector3(0f, selected.transform.position.y, 0f));
                        float distance;
                        if (plane.Raycast(ray, out distance))
                            dragOffset = selected.transform.position - ray.GetPoint(distance);
                    }
                    else
                    {
                        Select(null);
                        draggingObject = false;
                    }
                }
                else
                {
                    Select(null);
                    draggingObject = false;
                }
            }

            if (Input.GetMouseButton(0) && draggingObject && selected != null && !overPanel)
            {
                Ray ray = editorCamera.ScreenPointToRay(mouse);
                Plane plane = new Plane(Vector3.up,
                    new Vector3(0f, selected.transform.position.y, 0f));
                float distance;
                if (plane.Raycast(ray, out distance))
                {
                    Vector3 point = ray.GetPoint(distance) + dragOffset;
                    selected.transform.position = new Vector3(
                        point.x, selected.transform.position.y, point.z);
                }
            }
            if (Input.GetMouseButtonUp(0)) draggingObject = false;
        }

                private void HandleCameraControls()
        {
            if (editorCamera == null) return;

            if (Application.isMobilePlatform)
            {
                if (Input.touchCount >= 2)
                {
                    Touch first = Input.GetTouch(0);
                    Touch second = Input.GetTouch(1);
                    if (!IsScreenPointOverEditorUi(first.position) &&
                        !IsScreenPointOverEditorUi(second.position))
                    {
                        float previousDistance = Vector2.Distance(
                            first.position - first.deltaPosition,
                            second.position - second.deltaPosition);
                        float currentDistance = Vector2.Distance(first.position, second.position);
                        orbitDistance = Mathf.Clamp(
                            orbitDistance + (previousDistance - currentDistance) * 0.025f,
                            5f, 65f);
                        Vector2 delta = (first.deltaPosition + second.deltaPosition) * 0.5f;
                        Vector3 pan = (-editorCamera.transform.right * delta.x -
                                       editorCamera.transform.up * delta.y) *
                                      (orbitDistance * 0.002f);
                        orbitPivot += pan;
                        UpdateEditorCamera();
                    }
                }
                return;
            }

            if (IsPointerOverEditorUi()) return;
            if (Input.GetMouseButton(1))
            {
                orbitYaw += Input.GetAxis("Mouse X") * 3.0f;
                orbitPitch -= Input.GetAxis("Mouse Y") * 2.4f;
                orbitPitch = Mathf.Clamp(orbitPitch, 8f, 78f);
                UpdateEditorCamera();
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                orbitDistance = Mathf.Clamp(orbitDistance - scroll * 1.4f, 5f, 65f);
                UpdateEditorCamera();
            }

            if (Input.GetMouseButton(2))
            {
                Vector3 right = editorCamera.transform.right;
                Vector3 up = editorCamera.transform.up;
                Vector3 pan = (-right * Input.GetAxis("Mouse X") -
                               up * Input.GetAxis("Mouse Y")) * (orbitDistance * 0.012f);
                orbitPivot += pan;
                UpdateEditorCamera();
            }
        }

                private bool IsPointerOverEditorUi()
        {
            return IsScreenPointOverEditorUi(Input.mousePosition);
        }

        private bool IsScreenPointOverEditorUi(Vector2 screenPosition)
        {
            float guiY = Screen.height - screenPosition.y;
            if (screenPosition.x < PanelWidth + 18f || guiY < 48f) return true;
            if (screenPosition.x >= Screen.width - 252f && guiY >= 8f && guiY <= 202f)
                return true;

            float adminTop = Mathf.Min(204f, Mathf.Max(48f, Screen.height - 76f));
            if (screenPosition.x >= Screen.width - 152f && guiY >= adminTop - 8f &&
                guiY <= adminTop + 46f)
                return true;

            GameBootstrap bootstrap = GetComponent<GameBootstrap>();
            if (bootstrap != null && bootstrap.IsAdminPanelOpen)
            {
                float adminWidth = Mathf.Min(390f, Screen.width - 24f);
                float adminHeight = Mathf.Max(160f, Mathf.Min(540f, Screen.height - adminTop - 18f));
                float adminX = Screen.width - adminWidth - 12f;
                if (screenPosition.x >= adminX - 8f && guiY >= adminTop - 8f &&
                    guiY <= adminTop + adminHeight + 8f)
                    return true;
            }

            float quickbarWidth = Mathf.Min(330f, Mathf.Max(250f, Screen.width - 360f));
            float quickbarX = Mathf.Max(350f, Screen.width - quickbarWidth - 18f);
            return screenPosition.x >= quickbarX - 8f &&
                   guiY >= Screen.height - 302f && guiY <= Screen.height - 8f;
        }

        private void UpdateEditorCamera()
        {
            if (editorCamera == null) return;
            Quaternion rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            editorCamera.transform.position = orbitPivot + rotation * new Vector3(0f, 0f, -orbitDistance);
            editorCamera.transform.rotation = rotation;
        }

        private void HandleTransformShortcuts()
        {
            if (selected == null ||
                GUI.GetNameOfFocusedControl() == "CreativeEditorObjectName")
                return;

            float speed = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                ? 12f : 4f;
            Vector3 movement = Vector3.zero;

            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) movement.z += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) movement.z -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) movement.x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) movement.x -= 1f;
            if (Input.GetKey(KeyCode.R)) movement.y += 1f;
            if (Input.GetKey(KeyCode.F)) movement.y -= 1f;

            if (movement.sqrMagnitude > 0f)
                selected.transform.position += movement.normalized * speed * Time.deltaTime;

            float rotation = 90f * Time.deltaTime;
            if (Input.GetKey(KeyCode.Q)) selected.transform.Rotate(Vector3.up, -rotation, Space.World);
            if (Input.GetKey(KeyCode.E)) selected.transform.Rotate(Vector3.up, rotation, Space.World);

            if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace))
                DeleteSelected();

            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) &&
                Input.GetKeyDown(KeyCode.D))
                DuplicateSelected();

            if (Input.GetKeyDown(KeyCode.Escape)) Select(null);
        }

        private void Select(GameObject target)
        {
            selected = target;
            if (selected != null)
            {
                NetworkedProp networkProp = selected.GetComponent<NetworkedProp>();
                if (networkProp != null)
                    networkProp.RequestEditOwnershipServerRpc();
            }
            statusMessage = selected == null ? "Объект не выбран" : "Выбран: " + selected.name;
        }

        private bool IsOnline
        {
            get { return NetworkSession.Instance != null && NetworkSession.Instance.IsOnline; }
        }

        private void SyncNetworkObjects()
        {
            if (!IsOnline) return;

            NetworkedProp[] networkProps = FindObjectsOfType<NetworkedProp>();
            foreach (NetworkedProp networkProp in networkProps)
            {
                if (networkProp == null || objects.Contains(networkProp.gameObject)) continue;
                objects.Add(networkProp.gameObject);
                primitiveTypes[networkProp.gameObject] = (PrimitiveType)Mathf.Clamp(
                    networkProp.Shape.Value, 0, 5);
            }
        }

        private Renderer GetObjectRenderer(GameObject item)
        {
            if (item == null) return null;
            NetworkedProp networkProp = item.GetComponent<NetworkedProp>();
            return networkProp != null ? networkProp.VisualRenderer : item.GetComponent<Renderer>();
        }

        private PrimitiveType GetObjectPrimitive(GameObject item)
        {
            NetworkedProp networkProp = item != null ? item.GetComponent<NetworkedProp>() : null;
            if (networkProp != null)
                return (PrimitiveType)Mathf.Clamp(networkProp.Shape.Value, 0, 5);
            return primitiveTypes.ContainsKey(item) ? primitiveTypes[item] : PrimitiveType.Cube;
        }

        private Vector3 GetPlacementPosition()
        {
            Ray ray = editorCamera.ScreenPointToRay(
                new Vector3(Screen.width * 0.58f, Screen.height * 0.48f, 0f));
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            float distance;
            if (groundPlane.Raycast(ray, out distance))
                return ray.GetPoint(distance) + Vector3.up * 0.5f;
            return new Vector3(0f, 0.5f, 4f);
        }

        public void AddPrimitive(PrimitiveType primitive)
        {
            GameObject item = GameObject.CreatePrimitive(primitive);
            item.name = primitive.ToString() + " " + (objects.Count + 1);
            item.transform.position = GetPlacementPosition() + new Vector3((objects.Count % 4) * 1.35f, 0f, (objects.Count / 4) * 1.35f);

            Vector3 itemScale = Vector3.one;
            if (primitive == PrimitiveType.Plane)
                itemScale = new Vector3(0.12f, 1f, 0.12f);
            else if (primitive == PrimitiveType.Quad)
                itemScale = new Vector3(1.5f, 1.5f, 1.5f);

            if (IsOnline && NetworkPlayerAvatar.Local != null)
            {
                Vector3 networkPosition = item.transform.position;
                Destroy(item);
                NetworkPlayerAvatar.Local.RequestCreatePropServerRpc((int)primitive,
                    networkPosition, Quaternion.identity, itemScale, palette[0]);
                statusMessage = primitive + " отправлен в общую сцену";
                return;
            }

            item.transform.localScale = itemScale;
            Renderer renderer = item.GetComponent<Renderer>();
            if (renderer != null) renderer.material = CreateMaterial(palette[0]);
            objects.Add(item);
            primitiveTypes[item] = primitive;
            BreakableProp breakable = item.AddComponent<BreakableProp>();
            if (physicsEnabled)
            {
                breakable.ActivatePhysics();
                ConnectNearbyObject(item);
            }
            Select(item);
            statusMessage = item.name + " добавлен";
        }

        private static Material CreateMaterial(Color color)
        {
            return AeroForgeMaterials.Create(color);
        }

        private void SetSelectedColor(Color color)
        {
            if (selected == null) return;
            NetworkedProp networkProp = selected.GetComponent<NetworkedProp>();
            if (networkProp != null)
            {
                networkProp.RequestSetTintServerRpc(color);
                return;
            }
            Renderer renderer = GetObjectRenderer(selected);
            if (renderer != null) renderer.material.color = color;
        }

        private void DuplicateSelected()
        {
            if (selected == null) return;
            NetworkedProp networkProp = selected.GetComponent<NetworkedProp>();
            if (networkProp != null && IsOnline && NetworkPlayerAvatar.Local != null)
            {
                NetworkPlayerAvatar.Local.RequestCreatePropServerRpc(
                    (int)GetObjectPrimitive(selected),
                    selected.transform.position + new Vector3(1.2f, 0f, 1.2f),
                    selected.transform.rotation, selected.transform.localScale, networkProp.Tint.Value);
                statusMessage = "Копия отправлена в общую сцену";
                return;
            }
            GameObject clone = Instantiate(selected);
            clone.name = selected.name + " Copy";
            clone.transform.position += new Vector3(1.2f, 0f, 1.2f);
            objects.Add(clone);
            primitiveTypes[clone] = primitiveTypes.ContainsKey(selected) ? primitiveTypes[selected] : PrimitiveType.Cube;
            foreach (FixedJoint joint in clone.GetComponents<FixedJoint>()) Destroy(joint);
            BreakableProp cloneBreakable = clone.GetComponent<BreakableProp>();
            if (cloneBreakable == null) cloneBreakable = clone.AddComponent<BreakableProp>();
            if (physicsEnabled)
            {
                cloneBreakable.ActivatePhysics();
                ConnectNearbyObject(clone);
            }
            Select(clone);
            statusMessage = "Объект продублирован";
        }

        private void DeleteSelected()
        {
            if (selected == null) return;
            NetworkedProp networkProp = selected.GetComponent<NetworkedProp>();
            if (networkProp != null)
            {
                networkProp.RequestDeleteServerRpc();
                selected = null;
                statusMessage = "Объект удаляется у всех игроков";
                return;
            }
            GameObject target = selected;
            objects.Remove(target);
            primitiveTypes.Remove(target);
            selected = null;
            Destroy(target);
            statusMessage = "Объект удалён";
        }

        private void ClearScene()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
            {
                GameObject item = objects[i];
                if (item == null) continue;
                NetworkedProp networkProp = item.GetComponent<NetworkedProp>();
                if (networkProp != null) networkProp.RequestDeleteServerRpc();
                else Destroy(item);
            }
            objects.Clear();
            primitiveTypes.Clear();
            selected = null;
            physicsEnabled = false;
            statusMessage = "Сцена очищена";
        }

        private void TogglePhysics()
        {
            physicsEnabled = !physicsEnabled;
            if (physicsEnabled)
            {
                foreach (GameObject item in objects)
                {
                    if (item == null) continue;
                    BreakableProp breakable = item.GetComponent<BreakableProp>();
                    if (breakable == null) breakable = item.AddComponent<BreakableProp>();
                    breakable.ActivatePhysics();
                }
                ConnectNearbyObjects();
                statusMessage = "Soft Body включён: сетка и выпуклые коллайдеры деформируются, детали пружинят и разрушаются";
            }
            else
            {
                foreach (GameObject item in objects)
                {
                    if (item == null) continue;
                    BreakableProp breakable = item.GetComponent<BreakableProp>();
                    if (breakable != null) breakable.DeactivatePhysics();
                }
                statusMessage = "Физика остановлена";
            }
        }

        private void ConnectNearbyObjects()
        {
            int[] linkCounts = new int[objects.Count];
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject a = objects[i];
                if (a == null) continue;
                for (int j = i + 1; j < objects.Count; j++)
                {
                    GameObject b = objects[j];
                    if (b == null) continue;
                    if (Vector3.Distance(a.transform.position, b.transform.position) > LinkDistance)
                        continue;
                    if (linkCounts[i] >= 3 || linkCounts[j] >= 3) continue;

                    Rigidbody bodyA = a.GetComponent<Rigidbody>();
                    Rigidbody bodyB = b.GetComponent<Rigidbody>();
                    if (bodyA == null || bodyB == null) continue;
                    if (HasLink(bodyA, bodyB) || HasLink(bodyB, bodyA)) continue;

                    FixedJoint joint = a.AddComponent<FixedJoint>();
                    joint.connectedBody = bodyB;
                    joint.breakForce = 520f;
                    joint.breakTorque = 380f;
                    joint.enableCollision = false;
                    linkCounts[i]++;
                    linkCounts[j]++;
                }
            }
        }

        private void ConnectNearbyObject(GameObject item)
        {
            Rigidbody ownBody = item.GetComponent<Rigidbody>();
            if (ownBody == null) return;

            foreach (GameObject other in objects)
            {
                if (other == null || other == item) continue;
                if (Vector3.Distance(item.transform.position, other.transform.position) > LinkDistance)
                    continue;
                Rigidbody otherBody = other.GetComponent<Rigidbody>();
                if (otherBody == null || HasLink(ownBody, otherBody) || HasLink(otherBody, ownBody))
                    continue;

                FixedJoint joint = item.AddComponent<FixedJoint>();
                joint.connectedBody = otherBody;
                joint.breakForce = 520f;
                joint.breakTorque = 380f;
                joint.enableCollision = false;
                break;
            }
        }

        private static bool HasLink(Rigidbody host, Rigidbody connected)
        {
            foreach (FixedJoint joint in host.GetComponents<FixedJoint>())
                if (joint != null && joint.connectedBody == connected) return true;
            return false;
        }

        private void SaveScene()
        {
            CreativeSceneData scene = new CreativeSceneData();
            foreach (GameObject item in objects)
            {
                if (item == null) continue;
                Renderer renderer = GetObjectRenderer(item);
                scene.objects.Add(new CreativeObjectData
                {
                    primitive = (int)GetObjectPrimitive(item),
                    objectName = item.name,
                    position = item.transform.position,
                    rotation = item.transform.eulerAngles,
                    scale = item.transform.localScale,
                    color = renderer != null ? renderer.material.color : Color.white
                });
            }

            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(scene));
            PlayerPrefs.Save();
            statusMessage = "Сцена сохранена (" + scene.objects.Count + " объектов)";
        }

        private void LoadScene()
        {
            if (!PlayerPrefs.HasKey(SaveKey))
            {
                statusMessage = "Сохранённая сцена не найдена";
                return;
            }

            CreativeSceneData scene = JsonUtility.FromJson<CreativeSceneData>(
                PlayerPrefs.GetString(SaveKey));
            if (scene == null || scene.objects == null)
            {
                statusMessage = "Не удалось прочитать сохранение";
                return;
            }

            ClearScene();
            foreach (CreativeObjectData data in scene.objects)
            {
                PrimitiveType primitive = (PrimitiveType)Mathf.Clamp(data.primitive, 0, 5);
                if (IsOnline && NetworkPlayerAvatar.Local != null)
                {
                    NetworkPlayerAvatar.Local.RequestCreatePropServerRpc((int)primitive,
                        data.position, Quaternion.Euler(data.rotation), data.scale, data.color);
                    continue;
                }
                GameObject item = GameObject.CreatePrimitive(primitive);
                item.name = string.IsNullOrEmpty(data.objectName) ? primitive.ToString() : data.objectName;
                item.transform.position = data.position;
                item.transform.eulerAngles = data.rotation;
                item.transform.localScale = data.scale;

                Renderer renderer = item.GetComponent<Renderer>();
                if (renderer != null) renderer.material = CreateMaterial(data.color);
                objects.Add(item);
                primitiveTypes[item] = primitive;
            }

            statusMessage = "Сцена загружена (" + objects.Count + " объектов)";
        }

        private void EnsureStyles()
        {
            if (panelStyle != null) return;
            buttonTexture = MakeTexture(new Color(0.08f, 0.25f, 0.40f, 1f));
            buttonHoverTexture = MakeTexture(new Color(0.12f, 0.42f, 0.63f, 1f));
            panelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = MakeTexture(new Color(0.018f, 0.033f, 0.058f, 0.97f)) },
                border = new RectOffset(14, 14, 14, 14),
                padding = new RectOffset(14, 14, 14, 14)
            };
            headingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                normal = { textColor = new Color(0.72f, 0.8f, 0.88f) }
            };
            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                fixedHeight = 34,
                normal = { background = buttonTexture, textColor = Color.white },
                hover = { background = buttonHoverTexture, textColor = Color.white },
                active = { background = buttonHoverTexture, textColor = Color.white }
            };
            selectedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(0.35f, 0.75f, 1f) }
            };
        }

        private static Texture2D MakeTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private float DrawAxisSlider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(20f));
            float next = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.Label(value.ToString("0.0"), GUILayout.Width(42f));
            GUILayout.EndHorizontal();
            return next;
        }

        private void DrawInspector()
        {
            if (selected == null)
            {
                GUILayout.Label("Кликни по объекту в сцене, чтобы выбрать его.", smallStyle);
                return;
            }

            GUILayout.Label("ВЫБРАННЫЙ ОБЪЕКТ", smallStyle);
            GUILayout.Label(selected.name, selectedStyle);
            BreakableProp selectedBreakable = selected.GetComponent<BreakableProp>();
            if (selectedBreakable != null && physicsEnabled)
                GUILayout.Label("Прочность: " + selectedBreakable.Integrity.ToString("0") + "%", smallStyle);
            GUILayout.Space(4f);
            NetworkedProp selectedNetworkProp = selected.GetComponent<NetworkedProp>();
            if (IsOnline && selectedNetworkProp != null)
                GUILayout.Label(selected.name, selectedStyle);
            else
            {
                GUILayout.Label("Название", smallStyle);
                GUI.SetNextControlName("CreativeEditorObjectName");
                selected.name = GUILayout.TextField(selected.name);
            }

            GUILayout.Space(5f);
            GUILayout.Label("ПОЗИЦИЯ", smallStyle);
            Vector3 p = selected.transform.position;
            p.x = DrawAxisSlider("X", p.x, -50f, 50f);
            p.y = DrawAxisSlider("Y", p.y, -10f, 40f);
            p.z = DrawAxisSlider("Z", p.z, -50f, 50f);
            selected.transform.position = p;

            GUILayout.Space(5f);
            GUILayout.Label("ПОВОРОТ", smallStyle);
            Vector3 r = selected.transform.eulerAngles;
            r.x = DrawAxisSlider("X", r.x, 0f, 360f);
            r.y = DrawAxisSlider("Y", r.y, 0f, 360f);
            r.z = DrawAxisSlider("Z", r.z, 0f, 360f);
            selected.transform.eulerAngles = r;

            GUILayout.Space(5f);
            GUILayout.Label("РАЗМЕР", smallStyle);
            Vector3 s = selected.transform.localScale;
            s.x = DrawAxisSlider("X", s.x, 0.1f, 10f);
            s.y = DrawAxisSlider("Y", s.y, 0.1f, 10f);
            s.z = DrawAxisSlider("Z", s.z, 0.1f, 10f);
            selected.transform.localScale = s;

            GUILayout.Space(6f);
            GUILayout.Label("ЦВЕТ", smallStyle);
            GUILayout.BeginHorizontal();
            Color old = GUI.backgroundColor;
            for (int i = 0; i < palette.Length; i++)
            {
                GUI.backgroundColor = palette[i];
                if (GUILayout.Button(GUIContent.none, GUILayout.Width(27f), GUILayout.Height(24f)))
                    SetSelectedColor(palette[i]);
            }
            GUI.backgroundColor = old;
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Дублировать", buttonStyle)) DuplicateSelected();
            if (GUILayout.Button("Удалить", buttonStyle)) DeleteSelected();
            GUILayout.EndHorizontal();
        }

        private void OnGUI()
        {
            EnsureStyles();
            float panelHeight = Screen.height - 28f;
            GUI.Box(new Rect(14f, 14f, PanelWidth, panelHeight), GUIContent.none, panelStyle);

            GUILayout.BeginArea(new Rect(27f, 24f, PanelWidth - 26f, panelHeight - 20f));
            panelScroll = GUILayout.BeginScrollView(panelScroll);
            GUILayout.BeginHorizontal();
            GUILayout.Label("AEROFORGE  /  STUDIO", headingStyle);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("← В ГЛАВНОЕ МЕНЮ", buttonStyle))
            {
                GameBootstrap bootstrap = GetComponent<GameBootstrap>();
                if (bootstrap != null) bootstrap.ReturnToMainMenu();
            }
            GUILayout.Label("СВОБОДНЫЙ 3D-РЕДАКТОР", selectedStyle);
            GUILayout.Label("Создавай конструкции из 3D-форм и испытывай физику.", smallStyle);
            GUILayout.Space(10f);

            GUILayout.Label("ДОБАВИТЬ ОБЪЕКТ", smallStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Куб", buttonStyle)) AddPrimitive(PrimitiveType.Cube);
            if (GUILayout.Button("Сфера", buttonStyle)) AddPrimitive(PrimitiveType.Sphere);
            if (GUILayout.Button("Цилиндр", buttonStyle)) AddPrimitive(PrimitiveType.Cylinder);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Капсула", buttonStyle)) AddPrimitive(PrimitiveType.Capsule);
            if (GUILayout.Button("Плоскость", buttonStyle)) AddPrimitive(PrimitiveType.Plane);
            if (GUILayout.Button("Панель", buttonStyle)) AddPrimitive(PrimitiveType.Quad);
            GUILayout.EndHorizontal();

            GUILayout.Space(9f);
            GUILayout.Label("СВОЙСТВА ОБЪЕКТА", smallStyle);
            DrawInspector();

            GUILayout.Space(10f);
            GUILayout.Label("ФИЗИКА РАЗРУШЕНИЙ", smallStyle);
            if (IsOnline)
                GUILayout.Label("Физика и разрушения пока не синхронизируются в сетевой комнате.", smallStyle);
            else if (GUILayout.Button(physicsEnabled ? "ОСТАНОВИТЬ ФИЗИКУ" : "▶ ВКЛЮЧИТЬ ФИЗИКУ И РАЗРУШЕНИЯ", buttonStyle))
                TogglePhysics();

            GUILayout.Space(8f);
            GUILayout.Label("СЦЕНА", smallStyle);
            GUILayout.Label("Объектов: " + objects.Count, smallStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Сохранить", buttonStyle)) SaveScene();
            if (GUILayout.Button("Загрузить", buttonStyle)) LoadScene();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Очистить всю сцену", buttonStyle)) ClearScene();

            GUILayout.Space(8f);
            GUILayout.Label(statusMessage, selectedStyle);
            if (IsOnline)
            {
                GUILayout.Label("Сеть: " + NetworkSession.Instance.Status, selectedStyle);
                GUILayout.Label("Онлайн: " + NetworkSession.Instance.PlayerCount + " игроков. Создание, перемещение и раскраска объектов синхронизируются.", smallStyle);
                GUILayout.Label("Физика столкновений и разрушений пока не синхронизирована между игроками.", smallStyle);
                if (GUILayout.Button("ОТКЛЮЧИТЬСЯ ОТ КОМНАТЫ", buttonStyle))
                    NetworkSession.Instance.Disconnect();
            }
            GUILayout.Space(8f);
            GUILayout.Label("Управление:\nЛКМ — выбрать и двигать объект\nПКМ + мышь — вращать камеру\nКолесо — приближение\nСКМ + мышь — панорама\nWASD / стрелки — двигать объект\nR / F — вверх / вниз\nQ / E — вращать\nShift — быстрее\nCtrl + D — дубликат\nDelete — удалить\nВ сетевой игре: IJKL — движение игрока, U/O — поворот, T/G — высота", smallStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            GUI.Label(new Rect(PanelWidth + 34f, Screen.height - 30f, 600f, 20f),
                "AeroForge Creative Mode  •  ПКМ — камера  •  Колесо — масштаб", smallStyle);
        }
    }
}