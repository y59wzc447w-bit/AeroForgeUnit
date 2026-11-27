using UnityEngine;

namespace AeroForge
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        private VehicleBuilder builder;
        private Camera mainCamera;
        private bool showHelp = true;
        private GUIStyle titleStyle;
        private GUIStyle labelStyle;
        private GUIStyle hintStyle;
        private GUIStyle buttonStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartGame()
        {
            if (FindObjectOfType<GameBootstrap>() != null) return;
            GameObject bootstrap = new GameObject("AeroForge Game");
            bootstrap.AddComponent<GameBootstrap>();
        }

        private void Start()
        {
            CreateEnvironment();
            GameObject builderObject = new GameObject("Vehicle Builder");
            builder = builderObject.AddComponent<VehicleBuilder>();
            builder.Initialize();
            SetupCamera();
        }

        private void CreateEnvironment()
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Test Range Ground";
            ground.transform.position = new Vector3(0f, -0.55f, 18f);
            ground.transform.localScale = new Vector3(24f, 1f, 38f);
            ground.GetComponent<Renderer>().material.color = new Color(0.24f, 0.34f, 0.27f);

            GameObject runway = GameObject.CreatePrimitive(PrimitiveType.Cube);
            runway.name = "Runway";
            runway.transform.position = new Vector3(0f, -0.39f, 18f);
            runway.transform.localScale = new Vector3(11f, 0.08f, 75f);
            runway.GetComponent<Renderer>().material.color = new Color(0.19f, 0.2f, 0.22f);

            for (int i = 0; i < 10; i++)
            {
                GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mark.name = "Runway Marking";
                mark.transform.position = new Vector3(0f, -0.33f, -14f + i * 7f);
                mark.transform.localScale = new Vector3(0.18f, 0.025f, 3.2f);
                mark.GetComponent<Renderer>().material.color = Color.white;
                Destroy(mark.GetComponent<Collider>());
            }

            GameObject sun = new GameObject("Sun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.66f, 0.76f, 0.84f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0025f;
        }

        private void SetupCamera()
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            mainCamera = cameraObject.AddComponent<Camera>();
            mainCamera.fieldOfView = 70f;
            mainCamera.nearClipPlane = 0.1f;
            mainCamera.farClipPlane = 1200f;
            cameraObject.AddComponent<AudioListener>();

            ChaseCamera chase = cameraObject.AddComponent<ChaseCamera>();
            chase.Target = builder.CraftRoot;
            cameraObject.transform.position = new Vector3(0f, 7f, -13f);
            cameraObject.transform.LookAt(builder.CraftRoot.position);
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                normal = { textColor = Color.white }
            };
            hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.82f, 0.88f, 0.94f) }
            };
            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                fixedHeight = 31
            };
        }

        private void OnGUI()
        {
            if (builder == null || builder.Controller == null) return;
            EnsureStyles();
            CraftController craft = builder.Controller;
            bool flying = craft.FlightEnabled;

            GUI.Box(new Rect(14f, 14f, 290f, flying ? 184f : 440f), GUIContent.none);
            GUILayout.BeginArea(new Rect(27f, 22f, 264f, flying ? 168f : 422f));
            GUILayout.Label("AEROFORGE", titleStyle);
            GUILayout.Label(flying ? "РЕЖИМ ИСПЫТАНИЙ" : "КОНСТРУКТОР ТЕХНИКИ", labelStyle);
            GUILayout.Space(5f);

            if (!flying)
            {
                GUILayout.Label("Добавляй детали — собирай самолёт или дрон.", hintStyle);
                GUILayout.Space(7f);
                if (GUILayout.Button("+ Пара крыльев", buttonStyle)) builder.AddWingPair();
                if (GUILayout.Button("+ Двигатель", buttonStyle)) builder.AddEngine();
                if (GUILayout.Button("+ Ротор (до 4 шт.)", buttonStyle)) builder.AddRotor();
                if (GUILayout.Button("+ Батарея / аккумулятор", buttonStyle)) builder.AddBattery();
                if (GUILayout.Button("+ Хвостовое оперение", buttonStyle)) builder.AddTail();
                if (GUILayout.Button("+ Камера", buttonStyle)) builder.AddCamera();
                GUILayout.Space(5f);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Сохранить", buttonStyle)) builder.SaveDesign();
                if (GUILayout.Button("Загрузить", buttonStyle)) builder.LoadDesign();
                GUILayout.EndHorizontal();
                if (GUILayout.Button("ОЧИСТИТЬ СБОРКУ", buttonStyle)) builder.ClearParts();
                GUILayout.Space(6f);
                if (GUILayout.Button("▶ НАЧАТЬ ИСПЫТАНИЯ", buttonStyle)) craft.SetFlightEnabled(true);
                GUILayout.Label("Модулей установлено: " + builder.PartCount, hintStyle);
            }
            else
            {
                GUILayout.Label("Скорость: " + craft.SpeedKmh.ToString("0") + " км/ч", labelStyle);
                GUILayout.Label("Высота: " + craft.Altitude.ToString("0.0") + " м", labelStyle);
                GUILayout.Space(8f);
                if (GUILayout.Button("Вернуться в конструктор", buttonStyle)) craft.SetFlightEnabled(false);
                if (GUILayout.Button("Сбросить на площадку", buttonStyle)) builder.ResetCraft();
                GUILayout.Space(8f);
                GUILayout.Label("W / S — тангаж    A / D — крен", hintStyle);
                GUILayout.Label("Q / E — рыскание", hintStyle);
                GUILayout.Label("Shift — полный газ", hintStyle);
                GUILayout.Label("Ctrl — уменьшить тягу", hintStyle);
            }
            GUILayout.EndArea();

            GUI.Label(new Rect(16f, Screen.height - 28f, 600f, 22f),
                "AeroForge Prototype  •  Unity 3D  •  Упрощённая физика полёта", hintStyle);
        }
    }
}
