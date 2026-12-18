using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Jakeventure.EditorTools
{
    public class IceEnemyPrefabBuilder : EditorWindow
    {
        private const string FRAMES_ROOT = "Assets/SpriteMap/GeneratedIceEnemies";
        private const string ANIMS_ROOT  = "Assets/Animations/IceKingdom";
        private const string PREFAB_ROOT = "Assets/Prefab/IceKingdom";
        private const string SPAWN_GROUP_NAME = "=== ICE KINGDOM ENEMIES ===";

        private int wormCount = 5;
        private int rhinoCount = 4;
        private int giantCount = 3;
        private bool spawnBossIceKing = true;

        [MenuItem("Tools/Jakeventure/Build & Spawn Ice Enemies + Ice King")]
        public static void ShowWindow()
        {
            var win = GetWindow<IceEnemyPrefabBuilder>("Ice Enemies Builder");
            win.minSize = new Vector2(390, 380);
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            EditorGUILayout.LabelField("TỰ ĐỘNG TẠO ANIMATION, PREFAB & SPAWN QUÁI BĂNG", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Tự động tạo Animation Clip (Idle/Walk/Attack + Animation Events), AnimatorController khớp 100% FSM hiện tại, Prefab hoàn chỉnh cho 3 quái băng (IceWorm, IceRhino, IceGiant) + Boss Ice King và rải vào Map Băng.",
                MessageType.Info);

            GUILayout.Space(8);
            GUI.backgroundColor = new Color(0.35f, 0.85f, 1f);
            if (GUILayout.Button("BƯỚC 1: TẠO TOÀN BỘ ANIMATION & 4 PREFAB QUÁI + BOSS", GUILayout.Height(42)))
            {
                BuildAllIceEnemies();
            }

            GUILayout.Space(12);
            GUI.backgroundColor = Color.white;
            EditorGUILayout.LabelField("Cấu hình số lượng rải vào Map Băng hiện tại:", EditorStyles.boldLabel);
            wormCount = EditorGUILayout.IntSlider("Số Sâu Băng (IceWorm)", wormCount, 0, 15);
            rhinoCount = EditorGUILayout.IntSlider("Số Tê Giác Băng (IceRhino)", rhinoCount, 0, 12);
            giantCount = EditorGUILayout.IntSlider("Số Khổng Lồ Băng (IceGiant)", giantCount, 0, 10);
            spawnBossIceKing = EditorGUILayout.Toggle("Spawn Boss Ice King tại Đấu trường", spawnBossIceKing);

            GUILayout.Space(8);
            GUI.backgroundColor = new Color(0.45f, 0.95f, 0.65f);
            if (GUILayout.Button("BƯỚC 2: TỰ ĐỘNG RẢI QUÁI & BOSS ICE KING VÀO MAP", GUILayout.Height(40)))
            {
                SpawnEnemiesIntoCurrentScene();
            }

            GUILayout.Space(6);
            GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);
            if (GUILayout.Button("Xóa Quái Băng cũ trong Scene", GUILayout.Height(28)))
            {
                ClearSpawnedEnemies();
            }
            GUI.backgroundColor = Color.white;
        }

        private struct EnemySpec
        {
            public string id;
            public string prefabName;
            public bool isBoss;
            public float ppu;
            public int maxHealth;
            public int damage;
            public int expReward;
            public float moveSpeed;
            public float detectRange;
            public float attackRange;
            public float weaponRange;
            public float attackCooldown;
            public float idleFps;
            public float walkFps;
            public float attackFps;
            public Vector2 colliderSize;
            public Vector2 colliderOffset;
            public Vector2 attackPointOffset;
        }

        private EnemySpec[] GetSpecs()
        {
            return new[]
            {
                new EnemySpec
                {
                    id = "IceWorm", prefabName = "IceWorm", isBoss = false,
                    ppu = 32f, maxHealth = 16, damage = 3, expReward = 10,
                    moveSpeed = 2.4f, detectRange = 6.5f, attackRange = 1.4f, weaponRange = 1.1f, attackCooldown = 1.8f,
                    idleFps = 6f, walkFps = 10f, attackFps = 10f,
                    colliderSize = new Vector2(0.75f, 0.65f), colliderOffset = new Vector2(0f, 0.35f),
                    attackPointOffset = new Vector2(0.55f, 0.4f)
                },
                new EnemySpec
                {
                    id = "IceRhino", prefabName = "IceRhino", isBoss = false,
                    ppu = 52f, maxHealth = 28, damage = 4, expReward = 18,
                    moveSpeed = 2.1f, detectRange = 7.5f, attackRange = 2.0f, weaponRange = 1.5f, attackCooldown = 2.2f,
                    idleFps = 8f, walkFps = 10f, attackFps = 11f,
                    colliderSize = new Vector2(1.45f, 1.0f), colliderOffset = new Vector2(0f, 0.55f),
                    attackPointOffset = new Vector2(0.95f, 0.6f)
                },
                new EnemySpec
                {
                    id = "IceGiant", prefabName = "IceGiant", isBoss = false,
                    ppu = 32f, maxHealth = 40, damage = 5, expReward = 28,
                    moveSpeed = 1.65f, detectRange = 7.5f, attackRange = 2.1f, weaponRange = 1.6f, attackCooldown = 2.5f,
                    idleFps = 7f, walkFps = 9f, attackFps = 12f,
                    colliderSize = new Vector2(1.1f, 1.1f), colliderOffset = new Vector2(0f, 0.6f),
                    attackPointOffset = new Vector2(0.95f, 0.65f)
                },
                new EnemySpec
                {
                    id = "IceKing", prefabName = "IceKing_Boss", isBoss = true,
                    ppu = 36f, maxHealth = 110, damage = 4, expReward = 160,
                    moveSpeed = 2.6f, detectRange = 14f, attackRange = 2.8f, weaponRange = 2.1f, attackCooldown = 2.4f,
                    idleFps = 8f, walkFps = 10f, attackFps = 12f,
                    colliderSize = new Vector2(1.25f, 1.35f), colliderOffset = new Vector2(0f, 0.75f),
                    attackPointOffset = new Vector2(1.2f, 0.8f)
                }
            };
        }

        private void BuildAllIceEnemies()
        {
            if (!Directory.Exists(FRAMES_ROOT))
            {
                EditorUtility.DisplayDialog("Thiếu thư mục Frames", $"Không tìm thấy thư mục:\n{FRAMES_ROOT}", "OK");
                return;
            }

            EnsureFolder("Assets/Animations");
            EnsureFolder(ANIMS_ROOT);
            EnsureFolder("Assets/Prefab");
            EnsureFolder(PREFAB_ROOT);

            EnemySpec[] specs = GetSpecs();
            try
            {
                for (int i = 0; i < specs.Length; i++)
                {
                    var spec = specs[i];
                    EditorUtility.DisplayProgressBar("Build Ice Enemies", $"Đang tạo Animation & Prefab: {spec.prefabName}...", (float)i / specs.Length);
                    BuildSingleEnemy(spec);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"<color=cyan>[IceEnemyPrefabBuilder]</color> Đã tạo xong toàn bộ Animation, Animator và 4 Prefab trong {PREFAB_ROOT}!");
        }

        private void BuildSingleEnemy(EnemySpec spec)
        {
            string animDir = $"{ANIMS_ROOT}/{spec.id}";
            EnsureFolder(animDir);

            // 1. Load & cấu hình Sprite cho Idle, Walk, Attack
            Sprite[] idleSprites   = LoadAndConfigureFrames($"{FRAMES_ROOT}/{spec.id}/Idle",   spec.ppu);
            Sprite[] walkSprites   = LoadAndConfigureFrames($"{FRAMES_ROOT}/{spec.id}/Walk",   spec.ppu);
            Sprite[] attackSprites = LoadAndConfigureFrames($"{FRAMES_ROOT}/{spec.id}/Attack", spec.ppu);

            if (idleSprites.Length == 0 || walkSprites.Length == 0 || attackSprites.Length == 0)
            {
                Debug.LogWarning($"[IceEnemyPrefabBuilder] Thiếu frame cho {spec.id}!");
                return;
            }

            // 2. Tạo 3 AnimationClip (.anim)
            AnimationClip idleClip   = CreateSpriteClip($"{animDir}/{spec.id}_Idle.anim",   idleSprites,   spec.idleFps,   true,  false);
            AnimationClip walkClip   = CreateSpriteClip($"{animDir}/{spec.id}_Walk.anim",   walkSprites,   spec.walkFps,   true,  false);
            AnimationClip attackClip = CreateSpriteClip($"{animDir}/{spec.id}_Attack.anim", attackSprites, spec.attackFps, false, true);

            // 3. Tạo AnimatorController khớp 100% với FSM (isIdle, isMoving, isAttacking)
            string ctrlPath = $"{animDir}/{spec.id}_Controller.controller";
            if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

            controller.AddParameter("isIdle", AnimatorControllerParameterType.Bool);
            controller.AddParameter("isMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("isAttacking", AnimatorControllerParameterType.Bool);

            var sm = controller.layers[0].stateMachine;
            var idleState   = sm.AddState("Idle");   idleState.motion   = idleClip;
            var walkState   = sm.AddState("Walk");   walkState.motion   = walkClip;
            var attackState = sm.AddState("Attack"); attackState.motion = attackClip;
            sm.defaultState = idleState;

            AddInstantTransition(idleState, walkState,   "isMoving",    true);
            AddInstantTransition(idleState, attackState, "isAttacking", true);

            AddInstantTransition(walkState, idleState,   "isIdle",      true);
            AddInstantTransition(walkState, attackState, "isAttacking", true);

            AddInstantTransition(attackState, walkState, "isMoving",    true);
            AddInstantTransition(attackState, idleState, "isIdle",      true);

            // 4. Tạo Prefab hoàn chỉnh gắn đủ FSM + Health + Combat + KnockBack
            GameObject root = new GameObject(spec.prefabName);
            root.tag = "Enemy";
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) root.layer = enemyLayer;

            SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = idleSprites[0];
            sr.sortingOrder = 2;

            Animator anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;

            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D col = root.AddComponent<BoxCollider2D>();
            col.size = spec.colliderSize;
            col.offset = spec.colliderOffset;

            GameObject detectObj = new GameObject("detectionPoint");
            detectObj.transform.SetParent(root.transform);
            detectObj.transform.localPosition = new Vector3(0f, spec.colliderOffset.y, 0f);

            GameObject atkObj = new GameObject("attackPoint");
            atkObj.transform.SetParent(root.transform);
            atkObj.transform.localPosition = new Vector3(spec.attackPointOffset.x, spec.attackPointOffset.y, 0f);

            Enemy_Health health = root.AddComponent<Enemy_Health>();
            health.maxHealth = spec.maxHealth;
            health.currentHealth = spec.maxHealth;
            health.expReward = spec.expReward;

            Enemy_Combat combat = root.AddComponent<Enemy_Combat>();
            combat.damage = spec.damage;
            combat.attackPoint = atkObj.transform;
            combat.weaponRange = spec.weaponRange;
            combat.knockBackForce = spec.isBoss ? 7f : 4.5f;
            combat.stunTime = 0.25f;
            combat.playerLayer = LayerMask.GetMask("Player");

            root.AddComponent<Enemy_KnockBack>();

            if (spec.isBoss)
            {
                Enemy_Boss boss = root.AddComponent<Enemy_Boss>();
                boss.moveSpeed = spec.moveSpeed;
                boss.playerDetectRange = spec.detectRange;
                boss.attackRange = spec.attackRange;
                boss.attackCooldown = spec.attackCooldown;
                boss.detectionPoint = detectObj.transform;
                boss.attackPoint = atkObj.transform;
                boss.playerLayer = LayerMask.GetMask("Player");
                boss.obstacleLayer = LayerMask.GetMask("Default");
                boss.facingDirection = 1; // Sprite gốc nhìn sang phải
                boss.dashCooldown = 7f;
                boss.dashMinDistance = 3.5f;
                boss.dashMaxDistance = 9f;
            }
            else
            {
                Enemy_torchGoblin mob = root.AddComponent<Enemy_torchGoblin>();
                mob.moveSpeed = spec.moveSpeed;
                mob.playerDetectRange = spec.detectRange;
                mob.attackRange = spec.attackRange;
                mob.attackCooldown = spec.attackCooldown;
                mob.patrolRadius = 4.5f;
                mob.detectionPoint = detectObj.transform;
                mob.attackPoint = atkObj.transform;
                mob.playerLayer = LayerMask.GetMask("Player");
                mob.obstacleLayer = LayerMask.GetMask("Default");
                mob.facingDirection = 1; // Sprite gốc nhìn sang phải
            }

            string prefabPath = $"{PREFAB_ROOT}/{spec.prefabName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private Sprite[] LoadAndConfigureFrames(string folderPath, float ppu)
        {
            if (!Directory.Exists(folderPath)) return Array.Empty<Sprite>();
            string[] files = Directory.GetFiles(folderPath, "*.png").OrderBy(f => f).ToArray();
            List<Sprite> sprites = new List<Sprite>();

            foreach (string file in files)
            {
                string assetPath = file.Replace("\\", "/");
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    bool changed = false;
                    if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                    if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                    if (Mathf.Abs(importer.spritePixelsPerUnit - ppu) > 0.01f) { importer.spritePixelsPerUnit = ppu; changed = true; }
                    if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
                    if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }

                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    if (settings.spriteAlignment != (int)SpriteAlignment.Custom || Vector2.Distance(settings.spritePivot, new Vector2(0.5f, 0.08f)) > 0.01f)
                    {
                        settings.spriteAlignment = (int)SpriteAlignment.Custom;
                        settings.spritePivot = new Vector2(0.5f, 0.08f);
                        importer.SetTextureSettings(settings);
                        changed = true;
                    }

                    if (changed) importer.SaveAndReimport();
                }

                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sp != null) sprites.Add(sp);
            }

            return sprites.ToArray();
        }

        private AnimationClip CreateSpriteClip(string clipPath, Sprite[] sprites, float fps, bool loop, bool isAttackClip)
        {
            if (File.Exists(clipPath)) AssetDatabase.DeleteAsset(clipPath);

            AnimationClip clip = new AnimationClip();
            clip.frameRate = fps;

            EditorCurveBinding binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = sprites[i]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

            if (isAttackClip)
            {
                float totalDuration = (sprites.Length - 1) / fps;
                AnimationEvent hitEvt = new AnimationEvent
                {
                    time = totalDuration * 0.55f,
                    functionName = "Attack"
                };
                AnimationEvent endEvt = new AnimationEvent
                {
                    time = Mathf.Max(0.05f, totalDuration * 0.95f),
                    functionName = "FinishAttack"
                };
                AnimationUtility.SetAnimationEvents(clip, new[] { hitEvt, endEvt });
            }

            AssetDatabase.CreateAsset(clip, clipPath);
            return clip;
        }

        private void AddInstantTransition(AnimatorState from, AnimatorState to, string boolParam, bool expectedVal)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            t.AddCondition(expectedVal ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, boolParam);
        }

        // =========================================================================
        // RẢI QUÁI BĂNG & BOSS ICE KING VÀO MAP BĂNG HIỆN TẠI
        // =========================================================================
        private void ClearSpawnedEnemies()
        {
            GameObject existing = GameObject.Find(SPAWN_GROUP_NAME);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }
        }

        private void SpawnEnemiesIntoCurrentScene()
        {
            GameObject wormPrefab  = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFAB_ROOT}/IceWorm.prefab");
            GameObject rhinoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFAB_ROOT}/IceRhino.prefab");
            GameObject giantPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFAB_ROOT}/IceGiant.prefab");
            GameObject bossPrefab  = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFAB_ROOT}/IceKing_Boss.prefab");

            if (wormPrefab == null || rhinoPrefab == null || giantPrefab == null || bossPrefab == null)
            {
                BuildAllIceEnemies();
                wormPrefab  = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFAB_ROOT}/IceWorm.prefab");
                rhinoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFAB_ROOT}/IceRhino.prefab");
                giantPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFAB_ROOT}/IceGiant.prefab");
                bossPrefab  = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFAB_ROOT}/IceKing_Boss.prefab");
            }

            ClearSpawnedEnemies();
            GameObject group = new GameObject(SPAWN_GROUP_NAME);
            Undo.RegisterCreatedObjectUndo(group, "Spawn Ice Kingdom Enemies");

            // Xác định phạm vi bản đồ từ Confinder hoặc mặc định 80x80
            Bounds mapBounds = new Bounds(new Vector3(40f, 40f, 0f), new Vector3(72f, 72f, 0f));
            GameObject confiner = GameObject.Find("Confinder");
            if (confiner != null && confiner.TryGetComponent<PolygonCollider2D>(out var poly))
            {
                mapBounds = poly.bounds;
            }

            Vector3 spawnSafePos = new Vector3(mapBounds.center.x, mapBounds.min.y + 7f, 0f);
            GameObject spawnMarker = GameObject.Find("Player_SpawnPoint");
            if (spawnMarker != null) spawnSafePos = spawnMarker.transform.position;

            Vector3 bossPos = new Vector3(mapBounds.center.x, mapBounds.max.y - 10f, 0f);
            GameObject bossMarker = GameObject.Find("Boss_ArenaCenter");
            if (bossMarker != null) bossPos = bossMarker.transform.position;

            // 1. Spawn Boss Ice King ngay tại Đấu trường Boss phía Bắc
            if (spawnBossIceKing && bossPrefab != null)
            {
                GameObject bossInst = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, group.transform);
                bossInst.transform.position = bossPos;
            }

            // 2. Rải đều 3 loại quái băng vào các vị trí trống không chạm tường/nhà/nước
            int obstacleMask = LayerMask.GetMask("Default");
            List<Vector3> usedPositions = new List<Vector3> { spawnSafePos, bossPos };

            SpawnGroup(wormPrefab,  wormCount,  group.transform, mapBounds, obstacleMask, usedPositions, spawnSafePos, bossPos);
            SpawnGroup(rhinoPrefab, rhinoCount, group.transform, mapBounds, obstacleMask, usedPositions, spawnSafePos, bossPos);
            SpawnGroup(giantPrefab, giantCount, group.transform, mapBounds, obstacleMask, usedPositions, spawnSafePos, bossPos);

            Debug.Log($"<color=cyan>[IceEnemyPrefabBuilder]</color> Đã rải {wormCount} IceWorm, {rhinoCount} IceRhino, {giantCount} IceGiant và Boss Ice King vào Map Băng!");
        }

        private void SpawnGroup(GameObject prefab, int count, Transform parent, Bounds bounds, int obstacleMask, List<Vector3> used, Vector3 playerSafe, Vector3 bossPos)
        {
            if (prefab == null || count <= 0) return;

            int spawned = 0;
            int attempts = 400;
            while (spawned < count && attempts-- > 0)
            {
                float x = UnityEngine.Random.Range(bounds.min.x + 5f, bounds.max.x - 5f);
                float y = UnityEngine.Random.Range(bounds.min.y + 5f, bounds.max.y - 5f);
                Vector3 candidate = new Vector3(x, y, 0f);

                // Không spawn ngay trên đầu điểm xuất phát của Player hoặc giữa đấu trường Boss
                if (Vector3.Distance(candidate, playerSafe) < 8f) continue;
                if (Vector3.Distance(candidate, bossPos) < 9f) continue;

                // Giữ khoảng cách giữa các con quái tối thiểu 5 ô
                bool tooClose = false;
                foreach (var u in used)
                {
                    if (Vector3.Distance(candidate, u) < 5f) { tooClose = true; break; }
                }
                if (tooClose) continue;

                // Đảm bảo không chạm tường, nhà, cây hay hồ băng
                Collider2D hit = Physics2D.OverlapCircle(candidate, 1.1f, obstacleMask);
                if (hit != null && !hit.isTrigger) continue;

                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                inst.transform.position = candidate;
                inst.name = $"{prefab.name}_{spawned + 1}";
                used.Add(candidate);
                spawned++;
            }
        }

        private void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            string name = Path.GetFileName(path);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
