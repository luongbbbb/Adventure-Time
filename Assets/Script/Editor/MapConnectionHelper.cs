using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Jakeventure.EditorTools
{
    public class MapConnectionHelper : EditorWindow
    {
        private string targetSceneName = "IceKingdom";
        private Vector2 spawnPosition = Vector2.zero;
        private bool useAutoSpawn = true;

        private static readonly string[] PersistentPrefabPaths = new[]
        {
            "Assets/Prefab/PersistentPrefab/GameManager.prefab",
            "Assets/Prefab/PersistentPrefab/Cameras.prefab",
            "Assets/Prefab/PersistentPrefab/PLayer UI.prefab",
            "Assets/Prefab/PersistentPrefab/Player.prefab",
            "Assets/Prefab/PersistentPrefab/InventoryCanvas.prefab",
            "Assets/Prefab/PersistentPrefab/ShopCanvas.prefab",
            "Assets/Prefab/PersistentPrefab/UIManager.prefab",
            "Assets/Prefab/PersistentPrefab/ExpCanvas.prefab",
        };

        [MenuItem("Tools/Jakeventure/Connect 3 Maps & Build Settings")]
        public static void ShowWindow()
        {
            var win = GetWindow<MapConnectionHelper>("3-Map Connection Helper");
            win.minSize = new Vector2(400, 430);
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            EditorGUILayout.LabelField("LIÊN KẾT 3 MAP (NHÀ CÂY ↔ KẸO ↔ BĂNG)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Công cụ giúp đồng bộ 3 Scene (SampleScene, Rpg1, IceKingdom) để chuyển cảnh có Loading, giữ nguyên 100% trạng thái nhân vật, bảng Skill, Inventory, Save/Load và Camera Confiner.",
                MessageType.Info);

            GUILayout.Space(8);
            EditorGUILayout.LabelField("BƯỚC 1: Đăng ký toàn bộ Scene vào Build Settings", EditorStyles.boldLabel);
            GUI.backgroundColor = new Color(0.35f, 0.85f, 1f);
            if (GUILayout.Button("TỰ ĐỘNG THÊM TẤT CẢ SCENE VÀO BUILD SETTINGS", GUILayout.Height(36)))
            {
                SyncBuildSettings();
            }

            GUILayout.Space(12);
            GUI.backgroundColor = Color.white;
            EditorGUILayout.LabelField("BƯỚC 2: Chuẩn hóa Scene đang mở (dùng cho IceKingdom / map mới)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Mở Scene IceKingdom (hoặc map chưa có UI/Skill), sau đó bấm nút dưới đây để tự động xóa Main Camera/Player lẻ bị trùng và gắn cụm Persistent (GameManager, Player, Skill, Inventory, Camera) chuẩn như Rpg1.",
                MessageType.None);
            GUI.backgroundColor = new Color(0.45f, 0.95f, 0.65f);
            if (GUILayout.Button("CHUẨN HÓA PERSISTENT OBJECTS CHO SCENE HIỆN TẠI", GUILayout.Height(38)))
            {
                SetupPersistentObjectsInCurrentScene();
            }

            GUILayout.Space(14);
            GUI.backgroundColor = Color.white;
            EditorGUILayout.LabelField("BƯỚC 3: Tạo Cổng Dịch Chuyển (SceneChanger) trong Scene đang mở", EditorStyles.boldLabel);

            string[] quickScenes = { "SampleScene", "Rpg1", "IceKingdom" };
            int idx = System.Array.IndexOf(quickScenes, targetSceneName);
            int newIdx = EditorGUILayout.Popup("Map đích muốn chuyển tới", idx >= 0 ? idx : 2, quickScenes);
            targetSceneName = quickScenes[newIdx];

            useAutoSpawn = EditorGUILayout.Toggle("Tự tìm Player_SpawnPoint", useAutoSpawn);
            if (!useAutoSpawn)
            {
                spawnPosition = EditorGUILayout.Vector2Field("Tọa độ Player xuất hiện", spawnPosition);
            }

            GUI.backgroundColor = new Color(1f, 0.82f, 0.38f);
            if (GUILayout.Button($"TẠO CỔNG DỊCH CHUYỂN TỚI '{targetSceneName}'", GUILayout.Height(36)))
            {
                CreatePortalInCurrentScene();
            }

            GUI.backgroundColor = Color.white;
        }

        private void SyncBuildSettings()
        {
            string[] orderedPreferred =
            {
                "Assets/Scenes/Menu.unity",
                "Assets/Scenes/SampleScene.unity",
                "Assets/Scenes/Rpg1.unity",
                "Assets/Scenes/IceKingdom.unity"
            };

            List<string> foundPaths = new List<string>();
            foreach (var p in orderedPreferred)
            {
                if (File.Exists(p)) foundPaths.Add(p);
            }

            // Thêm bất kỳ scene nào khác trong Assets/Scenes/
            if (Directory.Exists("Assets/Scenes"))
            {
                foreach (var f in Directory.GetFiles("Assets/Scenes", "*.unity"))
                {
                    string normalized = f.Replace("\\", "/");
                    if (!foundPaths.Contains(normalized))
                        foundPaths.Add(normalized);
                }
            }

            EditorBuildSettings.scenes = foundPaths.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            Debug.Log($"<color=cyan>[MapConnectionHelper]</color> Đã cập nhật Build Settings gồm {foundPaths.Count} Scene: " + string.Join(", ", foundPaths));
        }

        private void SetupPersistentObjectsInCurrentScene()
        {
            // Kiểm tra xem Scene đã có GameManager chưa
            GameManager existingGM = FindObjectOfType<GameManager>();
            if (existingGM != null)
            {
                EditorUtility.DisplayDialog("Đã có GameManager", "Scene này đã có sẵn GameManager & cụm Persistent Objects rồi!", "OK");
                return;
            }

            // Xóa Main Camera lẻ và Player lẻ nếu có để tránh trùng lặp khi đi từ màn trước sang
            GameObject strayCam = GameObject.Find("Main Camera");
            if (strayCam != null && strayCam.transform.parent == null)
            {
                Undo.DestroyObjectImmediate(strayCam);
            }

            GameObject strayPlayer = GameObject.FindWithTag("Player");
            if (strayPlayer != null)
            {
                Undo.DestroyObjectImmediate(strayPlayer);
            }

            // Tạo cụm Persistent từ Prefab gốc của dự án
            GameManager gm = null;
            List<GameObject> persistentList = new List<GameObject>();

            Vector3 spawnPos = Vector3.zero;
            GameObject spawnMarker = GameObject.Find("Player_SpawnPoint");
            if (spawnMarker != null) spawnPos = spawnMarker.transform.position;

            foreach (string path in PersistentPrefabPaths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogWarning($"[MapConnectionHelper] Không tìm thấy prefab: {path}");
                    continue;
                }

                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Undo.RegisterCreatedObjectUndo(inst, "Add Persistent Prefab");

                if (inst.TryGetComponent<GameManager>(out var foundGm))
                {
                    gm = foundGm;
                }
                else
                {
                    persistentList.Add(inst);
                    if (inst.CompareTag("Player"))
                    {
                        inst.transform.position = spawnPos;
                    }
                }
            }

            if (gm != null)
            {
                gm.persistentObjects = persistentList.ToArray();
                EditorUtility.SetDirty(gm);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("<color=lime>[MapConnectionHelper]</color> Đã gắn đầy đủ cụm Persistent Objects (GameManager, Player, Skill, Inventory, Camera) cho Scene hiện tại! Hãy bấm Ctrl+S để lưu Scene.");
        }

        private void CreatePortalInCurrentScene()
        {
            GameObject portal = new GameObject($"Teleport_To_{targetSceneName}");
            Undo.RegisterCreatedObjectUndo(portal, "Create Scene Portal");

            // Đặt cổng tại tâm nhìn SceneView hiện tại để bạn dễ thấy và kéo đặt ngay
            Vector3 pos = Vector3.zero;
            if (SceneView.lastActiveSceneView != null)
            {
                pos = SceneView.lastActiveSceneView.pivot;
                pos.z = 0f;
            }
            portal.transform.position = pos;

            BoxCollider2D col = portal.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(2.2f, 2.2f);

            SceneChanger changer = portal.AddComponent<SceneChanger>();
            changer.SceneToLoad = targetSceneName;
            changer.useAutoSpawnPoint = useAutoSpawn;
            changer.newPlayerPosition = spawnPosition;

            // Thêm ánh sáng xanh dịu báo hiệu vị trí cổng dịch chuyển
            Light2D glow = portal.AddComponent<Light2D>();
            glow.lightType = Light2D.LightType.Point;
            glow.color = new Color(0.25f, 0.85f, 1f, 1f);
            glow.intensity = 1.4f;
            glow.pointLightOuterRadius = 3.2f;
            glow.pointLightInnerRadius = 0.6f;

            Selection.activeGameObject = portal;
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"<color=cyan>[MapConnectionHelper]</color> Đã tạo cổng '{portal.name}'. Hãy kéo nó tới vị trí cửa/lối ra bạn muốn và bấm Ctrl+S!");
        }
    }
}
