using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jakeventure.EditorTools
{
    /// <summary>
    /// Công cụ 1-Click tự động chuyển đổi hàng loạt Quái & Boss rời rạc trong tất cả các Scene
    /// thành hệ thống Prefab đồng bộ có gắn đầy đủ cơ chế FSM (EnemyStateMachine).
    /// Mở tại menu: Tools -> Jakeventure -> Auto Prefab & FSM (All Enemies + Bosses)
    /// </summary>
    public class EnemyFsmPrefabMigrator : EditorWindow
    {
        private const string GOBLIN_PREFAB_DIR  = "Assets/Prefab/Enemy";
        private const string GOBLIN_PREFAB_PATH = "Assets/Prefab/Enemy/Enemy_torchGoblin.prefab";
        private const string BOSS_PREFAB_DIR    = "Assets/Prefab/Bosses";

        private string lastReport = "Nhấn nút bên dưới để tự động đóng gói Prefab & đồng bộ FSM cho toàn bộ Quái và 4 Boss.";
        private Vector2 scrollPos;

        [MenuItem("Tools/Jakeventure/Auto Prefab & FSM (All Enemies + Bosses)")]
        public static void ShowWindow()
        {
            var win = GetWindow<EnemyFsmPrefabMigrator>("FSM & Prefab Migrator");
            win.minSize = new Vector2(460, 420);
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            EditorGUILayout.LabelField("ĐỒNG BỘ PREFAB & CƠ CHẾ FSM TOÀN BỘ QUÁI + BOSS", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Công cụ giải quyết triệt để việc có quá nhiều quái rời rạc trong Scene:\n" +
                "1. Tạo Prefab chuẩn Enemy_torchGoblin.prefab (có FSM 5 trạng thái: Idle, Patrol, Chase né vật cản, Attack, KnockBack) và thay thế đồng loạt 34 Goblin ở SampleScene thành Prefab Instance đúng 100% vị trí cũ.\n" +
                "2. Đóng gói cả 4 Boss (Dark Finn, Marauder Leader, Marceline, Ice King) thành Prefab trong Assets/Prefab/Bosses/ kèm đầy đủ EnemyStateMachine.\n" +
                "3. Kiểm tra 3 Prefab Quái Băng (IceWorm, IceRhino, IceGiant) tại IceKingdom.",
                MessageType.Info);

            GUILayout.Space(10);
            GUI.backgroundColor = new Color(0.38f, 0.95f, 0.62f);
            if (GUILayout.Button("1-CLICK: TẠO PREFAB & GẮN FSM CHO TOÀN BỘ QUÁI + 4 BOSS", GUILayout.Height(46)))
            {
                RunFullMigration();
            }

            GUILayout.Space(6);
            GUI.backgroundColor = new Color(0.45f, 0.85f, 1f);
            if (GUILayout.Button("KIỂM TRA THỐNG KÊ FSM & PREFAB TOÀN BỘ SCENE", GUILayout.Height(34)))
            {
                RunAuditOnly();
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(10);
            EditorGUILayout.LabelField("Kết quả thực thi:", EditorStyles.boldLabel);
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos, EditorStyles.helpBox);
            EditorGUILayout.SelectableLabel(lastReport, EditorStyles.wordWrappedLabel, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void RunFullMigration()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string previousScenePath = SceneManager.GetActiveScene().path;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== KẾT QUẢ ĐỒNG BỘ PREFAB & FSM ===");

            EnsureFolder("Assets/Prefab");
            EnsureFolder(GOBLIN_PREFAB_DIR);
            EnsureFolder(BOSS_PREFAB_DIR);

            try
            {
                // 1. SampleScene: Tạo Enemy_torchGoblin.prefab & chuyển 34 Goblin rời thành Prefab Instance
                EditorUtility.DisplayProgressBar("FSM & Prefab Migrator", "Đang chuyển 34 Goblin ở SampleScene thành Prefab FSM...", 0.2f);
                int goblinsConverted = MigrateSampleSceneGoblins(sb);

                // 2. Kiểm tra & chuẩn hóa 3 Prefab Quái Băng (IceWorm, IceRhino, IceGiant)
                EditorUtility.DisplayProgressBar("FSM & Prefab Migrator", "Đang chuẩn hóa 3 Prefab Quái Băng...", 0.45f);
                VerifyIceEnemyPrefabs(sb);

                // 3. Đóng gói Prefab & gỡ sạch Enemy_Movement cũ cho cả 4 Boss
                EditorUtility.DisplayProgressBar("FSM & Prefab Migrator", "Đang đóng gói Prefab & FSM cho 4 Boss...", 0.75f);
                MigrateBossInScene("Assets/Scenes/Rpg1.unity",            $"{BOSS_PREFAB_DIR}/DarkFinn_Boss.prefab",         sb);
                MigrateBossInScene("Assets/Scenes/IceTower_Floor1.unity", $"{BOSS_PREFAB_DIR}/Marauder_Leader_Boss.prefab",  sb);
                MigrateBossInScene("Assets/Scenes/IceTower_Floor2.unity", $"{BOSS_PREFAB_DIR}/Marceline_Boss.prefab",        sb);
                MigrateBossInScene("Assets/Scenes/IceTower_Floor3.unity", $"{BOSS_PREFAB_DIR}/IceKing_Tower_Boss.prefab",    sb);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
                {
                    EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
                }

                sb.AppendLine($"\nHOÀN TẤT! Đã đồng bộ Prefab & FSM cho {goblinsConverted} Goblin, 3 dòng Quái Băng và 4 Boss!");
                lastReport = sb.ToString();
                Debug.Log($"<color=lime>[EnemyFsmPrefabMigrator]</color>\n{lastReport}");
                EditorUtility.DisplayDialog("Hoàn tất đồng bộ Prefab & FSM", lastReport, "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private int MigrateSampleSceneGoblins(StringBuilder sb)
        {
            string scenePath = "Assets/Scenes/SampleScene.unity";
            if (!File.Exists(scenePath))
            {
                sb.AppendLine($"- Không tìm thấy {scenePath}");
                return 0;
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Enemy_Health[] allEnemies = FindObjectsOfType<Enemy_Health>(true);
            List<GameObject> goblinList = new List<GameObject>();

            foreach (var eh in allEnemies)
            {
                if (eh == null) continue;
                if (eh.GetComponent<Enemy_Boss>() != null) continue;
                goblinList.Add(eh.gameObject);
            }

            if (goblinList.Count == 0)
            {
                sb.AppendLine("- SampleScene: Không tìm thấy quái thường nào.");
                return 0;
            }

            // Tạo hoặc cập nhật Prefab gốc Enemy_torchGoblin.prefab từ mẫu Goblin đầu tiên
            GameObject savedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GOBLIN_PREFAB_PATH);
            if (savedPrefab == null)
            {
                GameObject templateClone = Instantiate(goblinList[0]);
                templateClone.name = "Enemy_torchGoblin";
                templateClone.transform.position = Vector3.zero;
                templateClone.transform.rotation = Quaternion.identity;
                templateClone.transform.localScale = new Vector3(-1f, 1f, 1f);
                templateClone.SetActive(true);

                ConfigureGoblinFsmComponents(templateClone);

                savedPrefab = PrefabUtility.SaveAsPrefabAsset(templateClone, GOBLIN_PREFAB_PATH);
                DestroyImmediate(templateClone);
                sb.AppendLine($"- Đã tạo Prefab mới: {GOBLIN_PREFAB_PATH}");
            }
            else
            {
                GameObject prefabContents = PrefabUtility.LoadPrefabContents(GOBLIN_PREFAB_PATH);
                ConfigureGoblinFsmComponents(prefabContents);
                PrefabUtility.SaveAsPrefabAsset(prefabContents, GOBLIN_PREFAB_PATH);
                PrefabUtility.UnloadPrefabContents(prefabContents);
                savedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GOBLIN_PREFAB_PATH);
                sb.AppendLine($"- Đã cập nhật Prefab gốc: {GOBLIN_PREFAB_PATH}");
            }

            int replacedCount = 0;
            int alreadyLinkedCount = 0;

            foreach (var oldGo in goblinList)
            {
                if (oldGo == null) continue;

                GameObject sourceAsset = PrefabUtility.GetCorrespondingObjectFromSource(oldGo);
                if (sourceAsset == savedPrefab)
                {
                    alreadyLinkedCount++;
                    continue;
                }

                Transform parent = oldGo.transform.parent;
                int siblingIndex = oldGo.transform.GetSiblingIndex();
                Vector3 pos = oldGo.transform.position;
                Quaternion rot = oldGo.transform.rotation;
                Vector3 scale = oldGo.transform.localScale;
                string objName = oldGo.name;
                bool wasActive = oldGo.activeSelf;

                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(savedPrefab, parent);
                inst.name = objName;
                inst.transform.position = pos;
                inst.transform.rotation = rot;
                inst.transform.localScale = scale;
                inst.transform.SetSiblingIndex(siblingIndex);
                inst.SetActive(wasActive);

                DestroyImmediate(oldGo);
                replacedCount++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            sb.AppendLine($"- SampleScene: {replacedCount} Goblin chuyển mới sang Prefab FSM, {alreadyLinkedCount} Goblin đã là Prefab FSM (Tổng: {replacedCount + alreadyLinkedCount}).");
            return replacedCount + alreadyLinkedCount;
        }

        private static void ConfigureGoblinFsmComponents(GameObject go)
        {
            // 1. Gỡ bỏ hoàn toàn script Enemy_Movement cũ (chưa có FSM)
            foreach (var oldMove in go.GetComponents<Enemy_Movement>())
            {
                DestroyImmediate(oldMove, true);
            }

            // 2. Đảm bảo có điểm detectionPoint & attackPoint
            Transform det = go.transform.Find("detectionPoint");
            if (det == null)
            {
                GameObject d = new GameObject("detectionPoint");
                d.transform.SetParent(go.transform, false);
                d.transform.localPosition = new Vector3(0.95f, 0f, 0f);
                det = d.transform;
            }

            Transform atk = go.transform.Find("attackPoint");
            if (atk == null)
            {
                GameObject a = new GameObject("attackPoint");
                a.transform.SetParent(go.transform, false);
                a.transform.localPosition = new Vector3(0.32f, -0.1f, 0f);
                atk = a.transform;
            }

            // 3. Cấu hình chuẩn FSM 5 trạng thái (Enemy_torchGoblin)
            Enemy_torchGoblin fsm = go.GetComponent<Enemy_torchGoblin>();
            if (fsm == null) fsm = go.AddComponent<Enemy_torchGoblin>();
            fsm.enabled = true;
            fsm.moveSpeed = 2.5f;
            fsm.attackRange = 1.5f;
            fsm.playerDetectRange = 5f;
            fsm.attackCooldown = 1.5f;
            fsm.patrolRadius = 4f;
            fsm.facingDirection = -1;
            fsm.obstacleCheckDistance = 0.8f;
            fsm.obstacleCheckRadius = 0.3f;
            fsm.detectionPoint = det;
            fsm.attackPoint = atk;
            fsm.playerLayer = LayerMask.GetMask("Player");
            fsm.obstacleLayer = LayerMask.GetMask("Default");

            // 4. Đồng bộ thông số Souls-like (6 HP, 2 DMG, 3 EXP)
            Enemy_Health hp = go.GetComponent<Enemy_Health>();
            if (hp == null) hp = go.AddComponent<Enemy_Health>();
            hp.maxHealth = 6;
            hp.currentHealth = 6;
            hp.expReward = 3;

            Enemy_Combat combat = go.GetComponent<Enemy_Combat>();
            if (combat == null) combat = go.AddComponent<Enemy_Combat>();
            combat.damage = 2;
            combat.attackPoint = atk;
            combat.playerLayer = LayerMask.GetMask("Player");

            if (go.GetComponent<Enemy_KnockBack>() == null)
                go.AddComponent<Enemy_KnockBack>();
        }

        private void VerifyIceEnemyPrefabs(StringBuilder sb)
        {
            string[] icePrefabs =
            {
                "Assets/Prefab/IceKingdom/IceWorm.prefab",
                "Assets/Prefab/IceKingdom/IceRhino.prefab",
                "Assets/Prefab/IceKingdom/IceGiant.prefab"
            };

            int okCount = 0;
            foreach (string path in icePrefabs)
            {
                if (!File.Exists(path)) continue;
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                foreach (var oldMove in contents.GetComponents<Enemy_Movement>())
                    DestroyImmediate(oldMove, true);

                Enemy_torchGoblin fsm = contents.GetComponent<Enemy_torchGoblin>();
                if (fsm != null)
                {
                    fsm.enabled = true;
                    fsm.playerLayer = LayerMask.GetMask("Player");
                    fsm.obstacleLayer = LayerMask.GetMask("Default");
                    okCount++;
                }
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                PrefabUtility.UnloadPrefabContents(contents);
            }
            sb.AppendLine($"- IceKingdom: Đã xác nhận {okCount}/3 Prefab Quái Băng (IceWorm, IceRhino, IceGiant) có đầy đủ FSM.");
        }

        private void MigrateBossInScene(string scenePath, string prefabPath, StringBuilder sb)
        {
            if (!File.Exists(scenePath))
            {
                sb.AppendLine($"- Bỏ qua {scenePath} (chưa tồn tại).");
                return;
            }

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Enemy_Boss boss = FindObjectOfType<Enemy_Boss>(true);
            if (boss == null)
            {
                sb.AppendLine($"- {Path.GetFileNameWithoutExtension(scenePath)}: Không tìm thấy Enemy_Boss.");
                return;
            }

            GameObject bossGo = boss.gameObject;

            // Gỡ bỏ script Enemy_Movement cũ (nếu còn sót lại trên Dark Finn)
            foreach (var oldMove in bossGo.GetComponents<Enemy_Movement>())
            {
                DestroyImmediate(oldMove);
            }

            boss.enabled = true;
            IceTowerBossController towerCtrl = bossGo.GetComponent<IceTowerBossController>();
            if (towerCtrl != null) towerCtrl.enabled = true;

            if (!PrefabUtility.IsPartOfAnyPrefab(bossGo))
            {
                PrefabUtility.SaveAsPrefabAssetAndConnect(bossGo, prefabPath, InteractionMode.AutomatedAction);
                sb.AppendLine($"- {Path.GetFileNameWithoutExtension(scenePath)}: Đã đóng gói & liên kết Prefab Boss -> {prefabPath}");
            }
            else
            {
                PrefabUtility.SaveAsPrefabAsset(bossGo, prefabPath);
                sb.AppendLine($"- {Path.GetFileNameWithoutExtension(scenePath)}: Đã cập nhật Prefab Boss -> {prefabPath}");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private void RunAuditOnly()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string previousScenePath = SceneManager.GetActiveScene().path;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== BÁO CÁO KIỂM TRA FSM & PREFAB TOÀN GAME ===");

            string[] scenes =
            {
                "Assets/Scenes/SampleScene.unity",
                "Assets/Scenes/Rpg1.unity",
                "Assets/Scenes/IceKingdom.unity",
                "Assets/Scenes/IceTower_Floor1.unity",
                "Assets/Scenes/IceTower_Floor2.unity",
                "Assets/Scenes/IceTower_Floor3.unity"
            };

            foreach (string sp in scenes)
            {
                if (!File.Exists(sp)) continue;
                EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);

                Enemy_Health[] all = FindObjectsOfType<Enemy_Health>(true);
                int total = all.Length;
                int withFsm = 0;
                int isPrefab = 0;

                foreach (var eh in all)
                {
                    if (eh == null) continue;
                    var gob = eh.GetComponent<Enemy_torchGoblin>();
                    var bos = eh.GetComponent<Enemy_Boss>();
                    if ((gob != null && gob.enabled) || (bos != null && bos.enabled))
                        withFsm++;
                    if (PrefabUtility.IsPartOfPrefabInstance(eh.gameObject))
                        isPrefab++;
                }

                sb.AppendLine($"• {Path.GetFileNameWithoutExtension(sp)}: Tổng {total} Quái/Boss | Đã bật FSM: {withFsm}/{total} | Đã là Prefab: {isPrefab}/{total}");
            }

            if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }

            lastReport = sb.ToString();
            Debug.Log($"<color=cyan>[FSM Audit]</color>\n{lastReport}");
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
