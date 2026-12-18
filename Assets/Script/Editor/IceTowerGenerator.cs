using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Jakeventure.EditorTools
{
    public class IceTowerGenerator : EditorWindow
    {
        private const string PROPS_RES_DIR = "Assets/Resources/TowerProps";
        private const string FLOOR1_PATH = "Assets/Scenes/IceTower_Floor1.unity";
        private const string FLOOR2_PATH = "Assets/Scenes/IceTower_Floor2.unity";
        private const string FLOOR3_PATH = "Assets/Scenes/IceTower_Floor3.unity";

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

        private bool removeOutdoorIceKing = true;

        [MenuItem("Tools/Jakeventure/Build 3-Floor Ice Tower & Place Entrance")]
        public static void ShowWindow()
        {
            var win = GetWindow<IceTowerGenerator>("Ice Tower 3-Floor Builder");
            win.minSize = new Vector2(410, 360);
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            EditorGUILayout.LabelField("XÂY DỰNG THÁP BĂNG 3 TẦNG (BOSS RUSH TOWER)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Tự động tạo 3 Scene Phòng Boss Tháp Băng (Vàng -> Đỏ -> Xanh Băng Mặc Định), gắn sẵn 3 Boss (Marauder Leader khổng lồ, Marceline 2 Phase, Ice King Giáp Băng 2 Phase), cầu thang tele lên tầng tiếp theo và đặt Ngọn Tháp + Cửa Lối Vào tại Map 3 (IceKingdom).",
                MessageType.Info);

            GUILayout.Space(10);
            GUI.backgroundColor = new Color(0.35f, 0.85f, 1f);
            if (GUILayout.Button("BƯỚC 1: TẠO 3 SCENE TẦNG THÁP BĂNG & CẬP NHẬT BUILD SETTINGS", GUILayout.Height(42)))
            {
                BuildAllThreeTowerFloors();
            }

            GUILayout.Space(6);
            GUI.backgroundColor = new Color(0.95f, 0.50f, 0.58f);
            if (GUILayout.Button("CẬP NHẬT RIÊNG PHÒNG MARCELINE (TẦNG 2 - DARK CASTLE)", GUILayout.Height(36)))
            {
                RebuildFloor2DarkCastleOnly();
            }

            GUILayout.Space(6);
            GUI.backgroundColor = new Color(0.55f, 0.78f, 1f);
            if (GUILayout.Button("CẬP NHẬT RIÊNG PHÒNG BOSS CUỐI (TẦNG 3 - NGAI VÀNG BĂNG + COLLIDERS)", GUILayout.Height(36)))
            {
                RebuildFloor3ThroneRoomOnly();
            }

            GUILayout.Space(12);
            GUI.backgroundColor = Color.white;
            removeOutdoorIceKing = EditorGUILayout.ToggleLeft("Dọn Boss Ice King ngoài trời cũ (chuyển Ice King lên Tầng 3)", removeOutdoorIceKing);

            GUILayout.Space(6);
            GUI.backgroundColor = new Color(0.45f, 0.95f, 0.65f);
            if (GUILayout.Button("BƯỚC 2: ĐẶT THÁP BĂNG & CỬA LỐI VÀO VÀO MAP 3 (IceKingdom)", GUILayout.Height(42)))
            {
                PlaceTowerEntranceInIceKingdom();
            }
            GUI.backgroundColor = Color.white;
        }

        private void BuildAllThreeTowerFloors()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ConfigurePropSprites();

            try
            {
                // Tầng 1: Phòng VÀNG - Marauder Leader (Người khổng lồ râu vàng, scale to gấp đôi Finn)
                EditorUtility.DisplayProgressBar("Ice Tower Builder", "Đang tạo Tầng 1 (Phòng Vàng - Marauder Leader)...", 0.25f);
                CreateFloorScene(
                    FLOOR1_PATH,
                    floorIndex: 1,
                    roomTint: new Color(1f, 0.88f, 0.42f, 1f),
                    lightColor: new Color(1f, 0.92f, 0.65f, 1f),
                    bossType: TowerBossType.MarauderLeader,
                    bossName: "Marauder_Leader_Boss",
                    bossScale: 1.55f,
                    bossHpP1: 110,
                    bossHpP2: 110,
                    bossSpeed: 2.1f,
                    nextSceneName: "IceTower_Floor2");

                // Tầng 2: Phòng Dark Castle - Marceline (Công chúa Ma Cà Rồng 2 Phase -> Dơi Quỷ)
                EditorUtility.DisplayProgressBar("Ice Tower Builder", "Đang tạo Tầng 2 (Dark Castle - Marceline 2 Phase)...", 0.55f);
                CreateFloor2DarkCastleScene();

                // Tầng 3: Phòng Ngai Vàng Băng (IceThroneRoom.png) + đầy đủ Collider Cột Băng, Ngai Vàng, Tháp Băng
                EditorUtility.DisplayProgressBar("Ice Tower Builder", "Đang tạo Tầng 3 (Phòng Ngai Vàng Băng - Ice King Armor)...", 0.85f);
                CreateFloor3IceThroneScene();

                SyncAllScenesToBuildSettings();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log("<color=cyan>[IceTowerGenerator]</color> Đã tạo xong 3 tầng Tháp Băng (Vàng -> Đỏ -> Ngai Vàng Băng) và thêm vào Build Settings!");
        }

        private void RebuildFloor2DarkCastleOnly()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ConfigurePropSprites();
            CreateFloor2DarkCastleScene();
            SyncAllScenesToBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("<color=magenta>[IceTowerGenerator]</color> Đã cập nhật xong Phòng Marceline (IceTower_Floor2.unity) theo phong cách Dark Castle!");
        }

        /// <summary>
        /// Dựng Phòng Boss Tầng 2 (Marceline) theo đúng bố cục DarkCastleTileset trong ảnh mẫu:
        /// Tường đá xanh-đen, Cửa Quỷ Đầu Sừng ở giữa tường trên, 3 trụ bệ đá ma thuật bên phải,
        /// vòng tròn ma pháp trắng giữa sàn, nến tường & nến sàn phát sáng cam ấm áp.
        /// </summary>
        private void CreateFloor2DarkCastleScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("=== ICE TOWER FLOOR 2 (MARCELINE DARK CASTLE) ===");

            string dcDir = $"{PROPS_RES_DIR}/DarkCastle";
            Sprite roomBaseSp     = LoadAssetSprite($"{dcDir}/DarkCastleRoom_Base.png");
            Sprite evilGateClosed = LoadAssetSprite($"{dcDir}/EvilGate_Closed.png");
            Sprite evilGateOpen   = LoadAssetSprite($"{dcDir}/EvilGate_Open.png");
            Sprite pedPlainSp     = LoadAssetSprite($"{dcDir}/Pedestal_Plain.png");
            Sprite pedRedSp       = LoadAssetSprite($"{dcDir}/Pedestal_Red.png");
            Sprite wallCandleSp   = LoadAssetSprite($"{dcDir}/WallCandle.png");
            Sprite floorCandleSp  = LoadAssetSprite($"{dcDir}/FloorCandle.png");

            // 19x14 ô (304x224 px) -> phóng tỷ lệ 1.35f/ô cho rộng thoáng (~25.6 x 18.9 ô Unity)
            float tileUnit = 1.35f;
            float roomW = 19f * tileUnit;
            float roomH = 14f * tileUnit;

            // 1. Nền + Tường + Cửa sổ + Vòng tròn ma pháp
            GameObject bgObj = new GameObject("DarkCastle_RoomBase");
            bgObj.transform.SetParent(root.transform, false);
            bgObj.transform.localPosition = Vector3.zero;
            SpriteRenderer bgSr = bgObj.AddComponent<SpriteRenderer>();
            bgSr.sprite = roomBaseSp;
            bgSr.sortingOrder = -4;
            if (roomBaseSp != null)
            {
                bgObj.transform.localScale = new Vector3(
                    roomW / Mathf.Max(0.1f, roomBaseSp.bounds.size.x),
                    roomH / Mathf.Max(0.1f, roomBaseSp.bounds.size.y),
                    1f);
            }

            // Hàm đổi tọa độ lưới (col 0..18, row 0..13 tính từ trên xuống) sang tọa độ Unity
            Vector2 GridToWorld(float col, float rowFromTop)
            {
                float wx = -roomW * 0.5f + (col + 0.5f) * tileUnit;
                float wy =  roomH * 0.5f - (rowFromTop + 0.5f) * tileUnit;
                return new Vector2(wx, wy);
            }

            // 2. Cánh Cửa Quỷ Đầu Sừng (EvilGate) ở chính giữa tường đá phía trên -> tele lên Tầng 3 khi hạ Marceline!
            GameObject gateObj = new GameObject("EvilGate_To_IceTower_Floor3");
            gateObj.transform.SetParent(root.transform, false);
            gateObj.transform.localPosition = GridToWorld(9f, 1.0f);
            SpriteRenderer gateSr = gateObj.AddComponent<SpriteRenderer>();
            gateSr.sprite = evilGateClosed;
            gateSr.sortingOrder = -1;
            gateObj.transform.localScale = Vector3.one * (tileUnit * 2f); // 16px PPU=32 -> 0.5 unit/tile -> nhân 2*tileUnit cho khít 3x3 ô

            BoxCollider2D gateCol = gateObj.AddComponent<BoxCollider2D>();
            gateCol.isTrigger = true;
            gateCol.size = new Vector2(1.5f, 1.7f);
            gateCol.offset = new Vector2(0f, -0.35f);

            SceneChanger changer = gateObj.AddComponent<SceneChanger>();
            changer.SceneToLoad = "IceTower_Floor3";
            changer.useAutoSpawnPoint = true;
            changer.lockWhileBossAlive = true;
            changer.lockedSprite = evilGateClosed;
            changer.unlockedSprite = evilGateOpen;

            Light2D gateLight = gateObj.AddComponent<Light2D>();
            gateLight.lightType = Light2D.LightType.Point;
            gateLight.color = new Color(1f, 0.22f, 0.22f, 1f);
            gateLight.intensity = 1.4f;
            gateLight.pointLightOuterRadius = 4.0f;

            // 3. 3 Trụ Bệ Đá Ma Thuật bên phải sát chân tường trên (y hệt ảnh mẫu, có BoxCollider2D!)
            GameObject propsGroup = new GameObject("DarkCastle_Props");
            propsGroup.transform.SetParent(root.transform, false);

            Sprite[] pedSprites = { pedPlainSp, pedRedSp, pedRedSp };
            for (int i = 0; i < 3; i++)
            {
                GameObject ped = new GameObject($"MagicPedestal_{i + 1}");
                ped.transform.SetParent(propsGroup.transform, false);
                ped.transform.localPosition = GridToWorld(13.2f + i * 1.25f, 3.2f);
                ped.layer = 0;

                SpriteRenderer psr = ped.AddComponent<SpriteRenderer>();
                psr.sprite = pedSprites[i];
                psr.sortingOrder = 1;
                ped.transform.localScale = Vector3.one * (tileUnit * 2f);

                BoxCollider2D pcol = ped.AddComponent<BoxCollider2D>();
                pcol.size = new Vector2(0.45f, 0.55f);
                pcol.offset = new Vector2(0f, -0.15f);
            }

            // 4. Đèn Nến Gắn Tường (4 vị trí dọc tường trên) & Nến Đặt Sàn (5 vị trí rải quanh sàn)
            Vector2[] wallCandleCoords =
            {
                new Vector2(5.5f, 1.3f),
                new Vector2(13.2f, 1.3f),
                new Vector2(15.8f, 1.3f),
                new Vector2(18.0f, 1.3f),
            };
            for (int i = 0; i < wallCandleCoords.Length; i++)
            {
                CreateDarkCastleCandle(propsGroup.transform, $"WallCandle_{i + 1}", wallCandleSp,
                    GridToWorld(wallCandleCoords[i].x, wallCandleCoords[i].y), tileUnit * 2f, 0, 1.45f, 4.2f);
            }

            Vector2[] floorCandleCoords =
            {
                new Vector2(3.5f, 3.4f),
                new Vector2(12.0f, 3.5f),
                new Vector2(7.0f, 6.2f),
                new Vector2(11.0f, 10.6f),
                new Vector2(16.8f, 11.2f),
            };
            for (int i = 0; i < floorCandleCoords.Length; i++)
            {
                CreateDarkCastleCandle(propsGroup.transform, $"FloorCandle_{i + 1}", floorCandleSp,
                    GridToWorld(floorCandleCoords[i].x, floorCandleCoords[i].y), tileUnit * 1.85f, 0, 1.15f, 3.2f);
            }

            // 5. Hệ thống Tường Va Chạm bao kín 4 phía (chừa cửa vào phía Nam & cửa Quỷ phía Bắc)
            GameObject colGroup = new GameObject("Room_Colliders");
            colGroup.transform.SetParent(root.transform, false);
            CreateWall(colGroup.transform, "Wall_Top",         new Vector2(0f,  roomH * 0.5f - 1.5f * tileUnit), new Vector2(roomW, 3.0f * tileUnit));
            CreateWall(colGroup.transform, "Wall_Left",        new Vector2(-roomW * 0.5f + 0.5f * tileUnit, 0f), new Vector2(1.0f * tileUnit, roomH));
            CreateWall(colGroup.transform, "Wall_Right",       new Vector2( roomW * 0.5f - 0.5f * tileUnit, 0f), new Vector2(1.0f * tileUnit, roomH));
            CreateWall(colGroup.transform, "Wall_BottomLeft",  new Vector2(-roomW * 0.5f + 4.0f * tileUnit, -roomH * 0.5f + 0.5f * tileUnit), new Vector2(8.0f * tileUnit, 1.0f * tileUnit));
            CreateWall(colGroup.transform, "Wall_BottomRight", new Vector2( roomW * 0.5f - 4.0f * tileUnit, -roomH * 0.5f + 0.5f * tileUnit), new Vector2(8.0f * tileUnit, 1.0f * tileUnit));
            CreateWall(colGroup.transform, "Wall_BottomBack",  new Vector2(0f, -roomH * 0.5f - 0.3f), new Vector2(4.5f * tileUnit, 0.6f));

            // 6. Camera Confiner
            GameObject confObj = new GameObject("Confinder");
            confObj.transform.SetParent(root.transform, false);
            confObj.tag = "Confinder";
            PolygonCollider2D poly = confObj.AddComponent<PolygonCollider2D>();
            poly.isTrigger = true;
            poly.SetPath(0, new[]
            {
                new Vector2(-roomW * 0.5f, -roomH * 0.5f),
                new Vector2( roomW * 0.5f, -roomH * 0.5f),
                new Vector2( roomW * 0.5f,  roomH * 0.5f),
                new Vector2(-roomW * 0.5f,  roomH * 0.5f),
            });

            // 7. Ánh sáng URP 2D tối huyền bí kiểu Lâu Đài Ma Cà Rồng (nến cam vàng nổi bật cực đẹp!)
            GameObject lightObj = new GameObject("DarkCastle_GlobalLight2D");
            lightObj.transform.SetParent(root.transform, false);
            Light2D gl = lightObj.AddComponent<Light2D>();
            gl.lightType = Light2D.LightType.Global;
            gl.color = new Color(0.58f, 0.62f, 0.85f, 1f);
            gl.intensity = 0.72f;

            // 8. Điểm xuất hiện Finn ngay hành lang lối vào phía Nam
            Vector3 spawnPos = GridToWorld(9f, 12.1f);
            GameObject spawnMarker = new GameObject("Player_SpawnPoint");
            spawnMarker.transform.SetParent(root.transform, false);
            spawnMarker.transform.position = spawnPos;

            // 9. Boss Marceline (2 Phase -> Dơi Quỷ) đứng ngay tâm Vòng Tròn Ma Pháp Trắng!
            CreateTowerBossObject(
                root.transform,
                "Marceline_Boss",
                TowerBossType.Marceline,
                GridToWorld(9f, 7.6f),
                1.15f,
                90,
                130,
                2.6f);

            // 10. Cụm Persistent Objects
            AttachPersistentObjects(spawnPos);

            EditorSceneManager.SaveScene(scene, FLOOR2_PATH);
        }

        private void CreateDarkCastleCandle(Transform parent, string name, Sprite sp, Vector2 pos, float scale, int order, float intensity, float radius)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * scale;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = order;

            Light2D l = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = new Color(1f, 0.68f, 0.28f, 1f); // Ánh nến cam vàng ấm
            l.intensity = intensity;
            l.pointLightOuterRadius = radius;
            l.pointLightInnerRadius = radius * 0.2f;
        }

        private void RebuildFloor3ThroneRoomOnly()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ConfigurePropSprites();
            CreateFloor3IceThroneScene();
            SyncAllScenesToBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("<color=cyan>[IceTowerGenerator]</color> Đã cập nhật xong Phòng Boss Cuối (IceTower_Floor3.unity) với Ngai Vàng Băng & đầy đủ Collider!");
        }

        /// <summary>
        /// Dựng riêng Phòng Boss Cuối Tầng 3 (IceTower_Floor3.unity) dùng ảnh Cung Điện Ngai Vàng Băng (IceThroneRoom.png)
        /// kèm đầy đủ Collider chính xác cho: Ngai Vàng, 2 Tháp Băng, 8 Cột/Trụ Băng, 2 Dãy Vách Gai Băng và tường bao.
        /// </summary>
        private void CreateFloor3IceThroneScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("=== ICE TOWER FLOOR 3 (ICE THRONE ROOM) ===");

            Sprite throneRoomSp = LoadAssetSprite($"{PROPS_RES_DIR}/IceThroneRoom.png");
            Sprite stairSp      = LoadAssetSprite($"{PROPS_RES_DIR}/StairsUp.png");

            // Giữ đúng tỷ lệ 768x1008 (1 : 1.3125) cho không gian đấu trường rộng rãi
            float roomW = 24f;
            float roomH = 31.5f;

            // 1. Nền Cung Điện Ngai Vàng Băng
            GameObject bgObj = new GameObject("IceThroneRoom_Map");
            bgObj.transform.SetParent(root.transform, false);
            bgObj.transform.localPosition = Vector3.zero;
            SpriteRenderer bgSr = bgObj.AddComponent<SpriteRenderer>();
            bgSr.sprite = throneRoomSp;
            bgSr.color = Color.white;
            bgSr.sortingOrder = -4;
            if (throneRoomSp != null)
            {
                bgObj.transform.localScale = new Vector3(
                    roomW / Mathf.Max(0.1f, throneRoomSp.bounds.size.x),
                    roomH / Mathf.Max(0.1f, throneRoomSp.bounds.size.y),
                    1f);
            }

            // 2. Hệ thống Colliders chi tiết (Layer 0 = Default -> cả Player lẫn Boss đều va chạm chuẩn!)
            GameObject colGroup = new GameObject("Room_Colliders");
            colGroup.transform.SetParent(root.transform, false);

            // 2a. Vòm phía Bắc & 2 Tháp Băng lớn góc trên Trái/Phải
            CreateWall(colGroup.transform, "Wall_NorthArch",      new Vector2(0f,              0.38f * roomH), new Vector2(roomW,        0.24f * roomH));
            CreateWall(colGroup.transform, "Tower_TopLeft",       new Vector2(-0.37f * roomW,  0.27f * roomH), new Vector2(0.26f * roomW, 0.34f * roomH));
            CreateWall(colGroup.transform, "Tower_TopRight",      new Vector2( 0.37f * roomW,  0.27f * roomH), new Vector2(0.26f * roomW, 0.34f * roomH));

            // 2b. NGAI VÀNG BĂNG chính giữa phía trên + 2 cánh bệ tượng băng 2 bên
            CreateWall(colGroup.transform, "IceThrone_Main",      new Vector2(0f,              0.135f * roomH), new Vector2(0.17f * roomW, 0.21f * roomH));
            CreateWall(colGroup.transform, "IceThrone_LeftWing",  new Vector2(-0.145f * roomW, 0.055f * roomH), new Vector2(0.10f * roomW, 0.08f * roomH));
            CreateWall(colGroup.transform, "IceThrone_RightWing", new Vector2( 0.145f * roomW, 0.055f * roomH), new Vector2(0.10f * roomW, 0.08f * roomH));

            // 2c. 2 Dãy Vách Gai Băng dọc tường Trái & Phải
            CreateWall(colGroup.transform, "Wall_LeftIceSpikes",  new Vector2(-0.405f * roomW, -0.19f * roomH), new Vector2(0.19f * roomW, 0.62f * roomH));
            CreateWall(colGroup.transform, "Wall_RightIceSpikes", new Vector2( 0.405f * roomW, -0.19f * roomH), new Vector2(0.19f * roomW, 0.62f * roomH));

            // 2d. 6 CỘT BĂNG đối xứng 2 bên quảng trường chiến đấu + 2 trụ băng phía trên
            float[] pillarYs = { -0.095f, -0.20f, -0.31f };
            for (int i = 0; i < pillarYs.Length; i++)
            {
                CreateWall(colGroup.transform, $"IcePillar_Left_{i + 1}",  new Vector2(-0.235f * roomW, pillarYs[i] * roomH), new Vector2(0.055f * roomW, 0.045f * roomH));
                CreateWall(colGroup.transform, $"IcePillar_Right_{i + 1}", new Vector2( 0.235f * roomW, pillarYs[i] * roomH), new Vector2(0.055f * roomW, 0.045f * roomH));
            }
            CreateWall(colGroup.transform, "IceStatue_UpperLeft",  new Vector2(-0.20f * roomW, 0.16f * roomH), new Vector2(0.06f * roomW, 0.07f * roomH));
            CreateWall(colGroup.transform, "IceStatue_UpperRight", new Vector2( 0.20f * roomW, 0.16f * roomH), new Vector2(0.06f * roomW, 0.07f * roomH));

            // 2e. Tường phía Nam (chừa lối vào chính giữa)
            CreateWall(colGroup.transform, "Wall_SouthLeft",  new Vector2(-0.29f * roomW, -0.47f * roomH), new Vector2(0.42f * roomW, 0.06f * roomH));
            CreateWall(colGroup.transform, "Wall_SouthRight", new Vector2( 0.29f * roomW, -0.47f * roomH), new Vector2(0.42f * roomW, 0.06f * roomH));
            CreateWall(colGroup.transform, "Wall_SouthBack",  new Vector2( 0f,            -0.50f * roomH), new Vector2(0.24f * roomW, 0.04f * roomH));

            // 3. Camera Confiner vừa khít phòng Ngai Vàng
            GameObject confObj = new GameObject("Confinder");
            confObj.transform.SetParent(root.transform, false);
            confObj.tag = "Confinder";
            PolygonCollider2D poly = confObj.AddComponent<PolygonCollider2D>();
            poly.isTrigger = true;
            poly.SetPath(0, new[]
            {
                new Vector2(-roomW * 0.5f, -roomH * 0.5f),
                new Vector2( roomW * 0.5f, -roomH * 0.5f),
                new Vector2( roomW * 0.5f,  roomH * 0.5f),
                new Vector2(-roomW * 0.5f,  roomH * 0.5f),
            });

            // 4. Ánh sáng URP 2D tông xanh cung điện băng huyền ảo
            GameObject lightObj = new GameObject("Throne_GlobalLight2D");
            lightObj.transform.SetParent(root.transform, false);
            Light2D gl = lightObj.AddComponent<Light2D>();
            gl.lightType = Light2D.LightType.Global;
            gl.color = new Color(0.82f, 0.94f, 1f, 1f);
            gl.intensity = 0.88f;

            CreatePointLight(root.transform, "ThroneGlowLight", new Vector2(0f, 0.14f * roomH), new Color(0.35f, 0.88f, 1f, 1f), 1.7f, 6.5f);
            CreatePointLight(root.transform, "ArenaCenterGlow", new Vector2(0f, -0.20f * roomH), new Color(0.45f, 0.85f, 1f, 1f), 1.1f, 8.0f);

            // 5. Điểm xuất hiện Finn ngay cửa vào phía Nam
            Vector3 spawnPos = new Vector3(0f, -0.39f * roomH, 0f);
            GameObject spawnMarker = new GameObject("Player_SpawnPoint");
            spawnMarker.transform.SetParent(root.transform, false);
            spawnMarker.transform.position = spawnPos;

            // 6. Cổng / Cầu thang thoát chiến thắng phía Nam (bị phong ấn đỏ cho đến khi hạ gục Ice King!)
            GameObject exitObj = new GameObject("Stairs_To_IceKingdom");
            exitObj.transform.SetParent(root.transform, false);
            exitObj.transform.position = new Vector3(0f, -0.455f * roomH, 0f);

            SpriteRenderer stairSr = exitObj.AddComponent<SpriteRenderer>();
            stairSr.sprite = stairSp;
            stairSr.sortingOrder = -1;
            exitObj.transform.localScale = Vector3.one * 1.1f;

            BoxCollider2D exitCol = exitObj.AddComponent<BoxCollider2D>();
            exitCol.isTrigger = true;
            exitCol.size = new Vector2(1.8f, 1.5f);

            SceneChanger changer = exitObj.AddComponent<SceneChanger>();
            changer.SceneToLoad = "IceKingdom";
            changer.useAutoSpawnPoint = true;
            changer.lockWhileBossAlive = true;

            Light2D exitLight = exitObj.AddComponent<Light2D>();
            exitLight.lightType = Light2D.LightType.Point;
            exitLight.color = Color.red;
            exitLight.intensity = 1.6f;
            exitLight.pointLightOuterRadius = 3.5f;

            // 7. Boss Ice King (+ Bộ Giáp Băng Phase 2) đứng uy nghiêm ngay trước Ngai Vàng!
            CreateTowerBossObject(
                root.transform,
                "IceKing_Tower_Boss",
                TowerBossType.IceKingTower,
                new Vector3(0f, -0.04f * roomH, 0f),
                1.15f,
                110,
                180,
                2.5f);

            // 8. Gắn cụm Persistent Objects chuẩn
            AttachPersistentObjects(spawnPos);

            EditorSceneManager.SaveScene(scene, FLOOR3_PATH);
        }

        private void CreatePointLight(Transform parent, string name, Vector2 pos, Color color, float intensity, float radius)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Light2D l = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.pointLightOuterRadius = radius;
            l.pointLightInnerRadius = radius * 0.25f;
        }

        private void CreateFloorScene(
            string scenePath, int floorIndex, Color roomTint, Color lightColor,
            TowerBossType bossType, string bossName, float bossScale,
            int bossHpP1, int bossHpP2, float bossSpeed, string nextSceneName)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject($"=== ICE TOWER FLOOR {floorIndex} ===");

            // 1. Nền & Khung Phòng Boss từ phong boss.png (đổi màu Vàng / Đỏ / Mặc định)
            Sprite bgSp    = LoadAssetSprite($"{PROPS_RES_DIR}/BossRoomBg.png");
            Sprite frameSp = LoadAssetSprite($"{PROPS_RES_DIR}/BossRoomFrame.png");
            Sprite stairSp = LoadAssetSprite($"{PROPS_RES_DIR}/StairsUp.png");

            float roomW = 24f;
            float roomH = 16f;

            // Sàn phòng đấu trường màu đồng bộ
            GameObject floorBg = new GameObject("Room_FloorBg");
            floorBg.transform.SetParent(root.transform);
            floorBg.transform.position = Vector3.zero;
            SpriteRenderer bgSr = floorBg.AddComponent<SpriteRenderer>();
            bgSr.sprite = bgSp;
            bgSr.color = roomTint;
            bgSr.sortingOrder = -4;
            if (bgSp != null)
            {
                floorBg.transform.localScale = new Vector3(
                    roomW / Mathf.Max(0.1f, bgSp.bounds.size.x),
                    roomH / Mathf.Max(0.1f, bgSp.bounds.size.y),
                    1f);
            }

            // Khung viền tường băng phủ trên
            GameObject frameObj = new GameObject("Room_IceFrame");
            frameObj.transform.SetParent(root.transform);
            frameObj.transform.position = Vector3.zero;
            SpriteRenderer frSr = frameObj.AddComponent<SpriteRenderer>();
            frSr.sprite = frameSp;
            frSr.color = roomTint;
            frSr.sortingOrder = -2;
            if (frameSp != null)
            {
                frameObj.transform.localScale = new Vector3(
                    roomW / Mathf.Max(0.1f, frameSp.bounds.size.x),
                    roomH / Mathf.Max(0.1f, frameSp.bounds.size.y),
                    1f);
            }

            // 2. Bốn bức tường va chạm bao kín đấu trường (Layer Default)
            float halfW = roomW * 0.5f - 1.1f;
            float halfH = roomH * 0.5f - 1.1f;
            CreateWall(root.transform, "Wall_Top",    new Vector2(0f, halfH + 0.6f),  new Vector2(roomW, 1.2f));
            CreateWall(root.transform, "Wall_Bottom", new Vector2(0f, -halfH - 0.6f), new Vector2(roomW, 1.2f));
            CreateWall(root.transform, "Wall_Left",   new Vector2(-halfW - 0.6f, 0f), new Vector2(1.2f, roomH));
            CreateWall(root.transform, "Wall_Right",  new Vector2(halfW + 0.6f, 0f),  new Vector2(1.2f, roomH));

            // 3. Confiner bao vừa khít phòng Boss
            GameObject confObj = new GameObject("Confinder");
            confObj.transform.SetParent(root.transform);
            confObj.tag = "Confinder";
            PolygonCollider2D poly = confObj.AddComponent<PolygonCollider2D>();
            poly.isTrigger = true;
            poly.SetPath(0, new[]
            {
                new Vector2(-roomW * 0.5f, -roomH * 0.5f),
                new Vector2( roomW * 0.5f, -roomH * 0.5f),
                new Vector2( roomW * 0.5f,  roomH * 0.5f),
                new Vector2(-roomW * 0.5f,  roomH * 0.5f),
            });

            // 4. Ánh sáng URP 2D theo tông màu của từng tầng
            GameObject lightObj = new GameObject("Floor_GlobalLight2D");
            lightObj.transform.SetParent(root.transform);
            Light2D gl = lightObj.AddComponent<Light2D>();
            gl.lightType = Light2D.LightType.Global;
            gl.color = lightColor;
            gl.intensity = 0.92f;

            // 5. Điểm xuất hiện Player ở phía dưới giữa phòng
            Vector3 spawnPos = new Vector3(0f, -halfH + 1.6f, 0f);
            GameObject spawnMarker = new GameObject("Player_SpawnPoint");
            spawnMarker.transform.SetParent(root.transform);
            spawnMarker.transform.position = spawnPos;

            // 6. Cầu thang tele lên tầng tiếp theo (ở cạnh trên giữa phòng — tự động bị phong ấn khi Boss còn sống!)
            GameObject stairsObj = new GameObject($"Stairs_To_{nextSceneName}");
            stairsObj.transform.SetParent(root.transform);
            stairsObj.transform.position = new Vector3(0f, halfH - 0.7f, 0f);

            SpriteRenderer stairSr = stairsObj.AddComponent<SpriteRenderer>();
            stairSr.sprite = stairSp;
            stairSr.sortingOrder = -1;
            stairsObj.transform.localScale = Vector3.one * 1.15f;

            BoxCollider2D stairCol = stairsObj.AddComponent<BoxCollider2D>();
            stairCol.isTrigger = true;
            stairCol.size = new Vector2(1.8f, 1.8f);

            SceneChanger changer = stairsObj.AddComponent<SceneChanger>();
            changer.SceneToLoad = nextSceneName;
            changer.useAutoSpawnPoint = true;
            changer.lockWhileBossAlive = true; // Chỉ mở khóa cầu thang sau khi hạ Boss tầng này!

            Light2D stairLight = stairsObj.AddComponent<Light2D>();
            stairLight.lightType = Light2D.LightType.Point;
            stairLight.color = Color.red;
            stairLight.intensity = 1.5f;
            stairLight.pointLightOuterRadius = 3.5f;

            // 7. Tạo Boss của tầng ở trung tâm phòng
            CreateTowerBossObject(root.transform, bossName, bossType, new Vector3(0f, 1.5f, 0f), bossScale, bossHpP1, bossHpP2, bossSpeed);

            // 8. Gắn cụm Persistent Objects chuẩn để hỗ trợ chơi liền mạch & test trực tiếp từng tầng
            AttachPersistentObjects(spawnPos);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private void CreateTowerBossObject(
            Transform parent, string bossName, TowerBossType type, Vector3 pos,
            float scale, int hpP1, int hpP2, float speed)
        {
            GameObject bossObj = new GameObject(bossName);
            bossObj.transform.SetParent(parent);
            bossObj.transform.position = pos;
            bossObj.transform.localScale = Vector3.one * scale;
            bossObj.tag = "Enemy";
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) bossObj.layer = enemyLayer;

            SpriteRenderer sr = bossObj.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 3;

            bossObj.AddComponent<Animator>();

            Rigidbody2D rb = bossObj.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D col = bossObj.AddComponent<BoxCollider2D>();
            col.size = type == TowerBossType.MarauderLeader ? new Vector2(1.7f, 2.0f) : new Vector2(1.3f, 1.5f);
            col.offset = new Vector2(0f, col.size.y * 0.5f);

            GameObject det = new GameObject("detectionPoint");
            det.transform.SetParent(bossObj.transform);
            det.transform.localPosition = Vector3.zero;

            GameObject atk = new GameObject("attackPoint");
            atk.transform.SetParent(bossObj.transform);
            atk.transform.localPosition = new Vector3(1.1f, 0.7f, 0f);

            Enemy_Health hp = bossObj.AddComponent<Enemy_Health>();
            hp.maxHealth = hpP1;
            hp.currentHealth = hpP1;
            hp.expReward = type == TowerBossType.IceKingTower ? 160 : (type == TowerBossType.Marceline ? 110 : 85);

            Enemy_Combat combat = bossObj.AddComponent<Enemy_Combat>();
            combat.damage = 4;
            combat.attackPoint = atk.transform;
            combat.weaponRange = 2.0f;
            combat.knockBackForce = 7f;
            combat.stunTime = 0.25f;
            combat.playerLayer = LayerMask.GetMask("Player");

            bossObj.AddComponent<Enemy_KnockBack>();

            Enemy_Boss bossComp = bossObj.AddComponent<Enemy_Boss>();
            bossComp.useCustomController = true;
            bossComp.isDarkFinn = false;
            bossComp.moveSpeed = speed;
            bossComp.playerDetectRange = 22f;
            bossComp.attackRange = 2.5f;
            bossComp.detectionPoint = det.transform;
            bossComp.attackPoint = atk.transform;
            bossComp.playerLayer = LayerMask.GetMask("Player");
            bossComp.obstacleLayer = LayerMask.GetMask("Default");

            IceTowerBossController ctrl = bossObj.AddComponent<IceTowerBossController>();
            ctrl.bossType = type;
            ctrl.phase2MaxHealth = hpP2;
        }

        private void PlaceTowerEntranceInIceKingdom()
        {
            string iceScenePath = "Assets/Scenes/IceKingdom.unity";
            if (!File.Exists(iceScenePath))
            {
                EditorUtility.DisplayDialog("Không tìm thấy IceKingdom.unity", "Vui lòng tạo Map Băng trước!", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var iceScene = EditorSceneManager.OpenScene(iceScenePath, OpenSceneMode.Single);

            ConfigurePropSprites();

            // Dọn Tháp Băng cũ nếu đã từng đặt
            GameObject oldTower = GameObject.Find("=== ICE TOWER ENTRANCE ===");
            if (oldTower != null) Undo.DestroyObjectImmediate(oldTower);

            // Tùy chọn dọn Boss Ice King ngoài trời cũ để Ice King chính thức ở Tầng 3 Tháp Băng
            if (removeOutdoorIceKing)
            {
                foreach (var b in FindObjectsOfType<Enemy_Boss>())
                {
                    if (b != null && b.gameObject.name.ToLower().Contains("ice"))
                    {
                        Undo.DestroyObjectImmediate(b.gameObject);
                    }
                }
            }

            Vector3 towerBasePos = new Vector3(40f, 66f, 0f);
            GameObject bossMarker = GameObject.Find("Boss_ArenaCenter");
            if (bossMarker != null) towerBasePos = bossMarker.transform.position + new Vector3(0f, 1.5f, 0f);

            GameObject entranceRoot = new GameObject("=== ICE TOWER ENTRANCE ===");
            Undo.RegisterCreatedObjectUndo(entranceRoot, "Place Ice Tower Entrance");
            entranceRoot.transform.position = towerBasePos;

            // 1. Ngọn Tháp Băng KHỔNG LỒ (TowerMountain.png, pivot BottomCenter -> chân tháp đặt ngay tại gốc)
            Sprite towerSp = LoadAssetSprite($"{PROPS_RES_DIR}/TowerMountain.png");
            GameObject mountainObj = new GameObject("IceTower_Mountain");
            mountainObj.transform.SetParent(entranceRoot.transform, false);
            mountainObj.transform.localPosition = Vector3.zero;
            SpriteRenderer mSr = mountainObj.AddComponent<SpriteRenderer>();
            mSr.sprite = towerSp;
            mSr.sortingOrder = 4; // Nổi sừng sững trên cả tường biên phía sau!
            mountainObj.transform.localScale = Vector3.one * 1.35f; // Khổng lồ cao ~21 ô (gấp 15 lần Finn!)

            // 2 Collider chặn hai bên chân núi (chừa đúng lối đi ở giữa để Finn bước vào cánh cửa)
            CreateWall(entranceRoot.transform, "TowerBase_LeftWall",  new Vector2(-5.8f, 1.4f), new Vector2(8.5f, 2.8f));
            CreateWall(entranceRoot.transform, "TowerBase_RightWall", new Vector2( 5.8f, 1.4f), new Vector2(8.5f, 2.8f));

            // 2. Cánh Cửa Lối Vào Tháp nằm NGAY CHÍNH GIỮA DƯỚI CHÂN THÁP (khoét vào lòng chân núi băng)
            Sprite doorSp = LoadAssetSprite($"{PROPS_RES_DIR}/TowerDoorOpen.png");
            GameObject doorObj = new GameObject("Portal_To_IceTower_Floor1");
            doorObj.transform.SetParent(entranceRoot.transform, false);
            doorObj.transform.localPosition = new Vector3(0f, 1.15f, 0f);

            SpriteRenderer dSr = doorObj.AddComponent<SpriteRenderer>();
            dSr.sprite = doorSp;
            dSr.sortingOrder = 5; // Nằm ngay trên mặt chân tháp!
            doorObj.transform.localScale = Vector3.one * 1.65f;

            BoxCollider2D doorCol = doorObj.AddComponent<BoxCollider2D>();
            doorCol.isTrigger = true;
            doorCol.size = new Vector2(1.4f, 1.5f);

            SceneChanger changer = doorObj.AddComponent<SceneChanger>();
            changer.SceneToLoad = "IceTower_Floor1";
            changer.useAutoSpawnPoint = true;
            changer.lockWhileBossAlive = false;

            Light2D doorLight = doorObj.AddComponent<Light2D>();
            doorLight.lightType = Light2D.LightType.Point;
            doorLight.color = new Color(0.35f, 0.90f, 1f, 1f);
            doorLight.intensity = 2.0f;
            doorLight.pointLightOuterRadius = 5.5f;

            EditorSceneManager.SaveScene(iceScene);
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(towerBasePos + new Vector3(0f, 6f, 0f));
            }

            Debug.Log("<color=lime>[IceTowerGenerator]</color> Đã đặt Ngọn Tháp Băng KHỔNG LỒ & Cửa Lối Vào ngay dưới chân tháp tại Map 3 (IceKingdom.unity)!");
        }

        private void CreateWall(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            GameObject w = new GameObject(name);
            w.transform.SetParent(parent, false);
            w.transform.localPosition = pos;
            w.layer = 0;
            BoxCollider2D c = w.AddComponent<BoxCollider2D>();
            c.size = size;
        }

        private void AttachPersistentObjects(Vector3 playerSpawnPos)
        {
            GameManager gm = null;
            List<GameObject> persistentList = new List<GameObject>();

            foreach (string path in PersistentPrefabPaths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                if (inst.TryGetComponent<GameManager>(out var foundGm))
                {
                    gm = foundGm;
                }
                else
                {
                    persistentList.Add(inst);
                    if (inst.CompareTag("Player")) inst.transform.position = playerSpawnPos;
                }
            }

            if (gm != null)
            {
                gm.persistentObjects = persistentList.ToArray();
                EditorUtility.SetDirty(gm);
            }
        }

        private void ConfigurePropSprites()
        {
            if (!Directory.Exists(PROPS_RES_DIR)) return;
            foreach (string file in Directory.GetFiles(PROPS_RES_DIR, "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace("\\", "/");
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp != null)
                {
                    bool dirty = false;
                    if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
                    if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                    if (Mathf.Abs(imp.spritePixelsPerUnit - 32f) > 0.01f) { imp.spritePixelsPerUnit = 32f; dirty = true; }
                    FilterMode desiredFilter = path.EndsWith("IceThroneRoom.png") ? FilterMode.Bilinear : FilterMode.Point;
                    if (imp.filterMode != desiredFilter) { imp.filterMode = desiredFilter; dirty = true; }
                    if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }

                    // Đặt Pivot ở chân đế (BottomCenter) riêng cho TowerMountain.png để cánh cửa nằm khít dưới chân tháp
                    if (path.EndsWith("TowerMountain.png"))
                    {
                        var settings = new TextureImporterSettings();
                        imp.ReadTextureSettings(settings);
                        if (settings.spriteAlignment != (int)SpriteAlignment.BottomCenter)
                        {
                            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                            settings.spritePivot = new Vector2(0.5f, 0f);
                            imp.SetTextureSettings(settings);
                            dirty = true;
                        }
                    }

                    if (dirty) imp.SaveAndReimport();
                }
            }
        }

        private Sprite LoadAssetSprite(string path)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private void SyncAllScenesToBuildSettings()
        {
            string[] preferred =
            {
                "Assets/Scenes/Menu.unity",
                "Assets/Scenes/SampleScene.unity",
                "Assets/Scenes/Rpg1.unity",
                "Assets/Scenes/IceKingdom.unity",
                FLOOR1_PATH,
                FLOOR2_PATH,
                FLOOR3_PATH
            };

            List<string> paths = new List<string>();
            foreach (var p in preferred)
                if (File.Exists(p)) paths.Add(p);

            foreach (var f in Directory.GetFiles("Assets/Scenes", "*.unity"))
            {
                string norm = f.Replace("\\", "/");
                if (!paths.Contains(norm)) paths.Add(norm);
            }

            EditorBuildSettings.scenes = paths.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
        }
    }
}
