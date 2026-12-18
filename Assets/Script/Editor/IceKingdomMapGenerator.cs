using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace Jakeventure.EditorTools
{
    public class IceKingdomMapGenerator : EditorWindow
    {
        // Đường dẫn 2 bộ tileset người dùng đã thêm
        private const string BIOME10_PATH = "Assets/SpriteMap/Biome 10/Biome 10/10 - Tileset - Transparent.png";
        private const string WINTER_VILLAGE_PATH = "Assets/SpriteMap/WINTER VILLAGE/WINTER VILLAGE/WINTER VILLAGE ASSET.png";
        private const string GENERATED_ROOT = "Assets/SpriteMap/GeneratedIceMap";
        private const string SPRITES_DIR = GENERATED_ROOT + "/Sprites";
        private const string TILES_DIR = GENERATED_ROOT + "/Tiles";
        private const string MAP_ROOT_NAME = "=== ICE KINGDOM MAP ===";

        // Tham số cấu hình bản đồ
        private int mapWidth = 80;
        private int mapHeight = 80;
        private int seed = 2026;
        private int houseCount = 12;
        private float treeDensity = 0.03f;
        private float rockDensity = 0.035f;
        private bool addSnowfall = true;
        private bool addIceLighting = true;
        private bool addCameraConfiner = true;

        private Vector2 scrollPos;

        [MenuItem("Tools/Jakeventure/Ice Kingdom Map Generator")]
        public static void ShowWindow()
        {
            var win = GetWindow<IceKingdomMapGenerator>("Ice Map Generator");
            win.minSize = new Vector2(380, 480);
        }

        private void OnGUI()
        {
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            GUILayout.Space(8);
            EditorGUILayout.LabelField("CÔNG CỤ TỰ ĐỘNG SINH MAP BĂNG (ICE KINGDOM)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Tự động trích xuất Sprite/Tile từ 'Biome 10' và 'WINTER VILLAGE', sau đó dùng thuật toán Perlin Noise + Quy hoạch làng tuyết để dựng bản đồ hoàn chỉnh (Tilemap, Collider, Tuyết rơi, Ánh sáng 2D, Confiner).",
                MessageType.Info);

            GUILayout.Space(8);
            EditorGUILayout.LabelField("1. Kích thước & Hạt giống (Seed)", EditorStyles.boldLabel);
            mapWidth = EditorGUILayout.IntSlider("Chiều rộng (ô)", mapWidth, 36, 100);
            mapHeight = EditorGUILayout.IntSlider("Chiều cao (ô)", mapHeight, 30, 80);

            EditorGUILayout.BeginHorizontal();
            seed = EditorGUILayout.IntField("Seed ngẫu nhiên", seed);
            if (GUILayout.Button("Random Seed", GUILayout.Width(110)))
            {
                seed = UnityEngine.Random.Range(1, 999999);
            }
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(8);
            EditorGUILayout.LabelField("2. Mật độ công trình & Thiên nhiên", EditorStyles.boldLabel);
            houseCount = EditorGUILayout.IntSlider("Số nhà / lều làng tuyết", houseCount, 2, 20);
            treeDensity = EditorGUILayout.Slider("Mật độ cây mùa đông", treeDensity, 0.01f, 0.12f);
            rockDensity = EditorGUILayout.Slider("Mật độ đá & tinh thể băng", rockDensity, 0.01f, 0.10f);

            GUILayout.Space(8);
            EditorGUILayout.LabelField("3. Hiệu ứng & Hệ thống", EditorStyles.boldLabel);
            addSnowfall = EditorGUILayout.Toggle("Tạo hiệu ứng tuyết rơi", addSnowfall);
            addIceLighting = EditorGUILayout.Toggle("Tạo ánh sáng URP 2D tông băng", addIceLighting);
            addCameraConfiner = EditorGUILayout.Toggle("Tạo Camera Confiner (Tag: Confinder)", addCameraConfiner);

            GUILayout.Space(14);
            GUI.backgroundColor = new Color(0.35f, 0.85f, 1f);
            if (GUILayout.Button("TỰ ĐỘNG SINH MAP BĂNG VÀO SCENE HIỆN TẠI", GUILayout.Height(42)))
            {
                GenerateMapInCurrentScene();
            }

            GUILayout.Space(6);
            GUI.backgroundColor = new Color(0.45f, 0.95f, 0.65f);
            if (GUILayout.Button("TẠO SCENE MỚI (IceKingdom.unity) & SINH MAP", GUILayout.Height(36)))
            {
                CreateNewIceSceneAndGenerate();
            }

            GUILayout.Space(6);
            GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);
            if (GUILayout.Button("Xóa Map Băng cũ trong Scene", GUILayout.Height(28)))
            {
                ClearExistingMap();
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(10);
            EditorGUILayout.EndScrollView();
        }

        private void CreateNewIceSceneAndGenerate()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var newScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            if (Camera.main != null)
            {
                Camera.main.orthographic = true;
                Camera.main.orthographicSize = 7f;
                Camera.main.backgroundColor = new Color(0.08f, 0.14f, 0.24f, 1f);
                Camera.main.transform.position = new Vector3(mapWidth * 0.5f, mapHeight * 0.25f, -10f);
            }

            GenerateMapInCurrentScene();

            string scenePath = "Assets/Scenes/IceKingdom.unity";
            EditorSceneManager.SaveScene(newScene, scenePath);
            AssetDatabase.Refresh();
            Debug.Log($"<color=cyan>[IceKingdomMapGenerator]</color> Đã tạo và lưu Scene mới tại: {scenePath}");
        }

        private void ClearExistingMap()
        {
            GameObject existing = GameObject.Find(MAP_ROOT_NAME);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
                Debug.Log("[IceKingdomMapGenerator] Đã xóa Map Băng cũ trong Scene.");
            }
        }

        private void GenerateMapInCurrentScene()
        {
            if (!File.Exists(BIOME10_PATH) || !File.Exists(WINTER_VILLAGE_PATH))
            {
                EditorUtility.DisplayDialog(
                    "Không tìm thấy Tileset",
                    $"Vui lòng kiểm tra 2 file ảnh:\n- {BIOME10_PATH}\n- {WINTER_VILLAGE_PATH}",
                    "OK");
                return;
            }

            EditorUtility.DisplayProgressBar("Ice Kingdom Generator", "Đang trích xuất Sprite & Tile từ Biome 10 và Winter Village...", 0.2f);
            IceAssetPack pack;
            try
            {
                pack = BuildOrLoadAssets();
            }
            catch (Exception ex)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogError("[IceKingdomMapGenerator] Lỗi khi trích xuất asset: " + ex);
                return;
            }

            EditorUtility.DisplayProgressBar("Ice Kingdom Generator", "Đang sinh địa hình, hồ băng, đường làng và công trình...", 0.65f);
            try
            {
                ClearExistingMap();
                BuildProceduralMap(pack);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"<color=cyan>[IceKingdomMapGenerator]</color> Đã sinh hoàn tất Map Băng ({mapWidth}x{mapHeight}, Seed={seed})!");
        }

        // =========================================================================
        // 1. TRÍCH XUẤT SPRITE & TILE TỪ 2 BỘ TILESET GỐC (KHÔNG SỬA FILE GỐC)
        // =========================================================================
        private class IceAssetPack
        {
            public Tile[] snowTiles;
            public Tile[] waterTiles;
            public Tile cliffTop, cliffWall1, cliffWall2, cliffWallBot, cliffSolid1, cliffSolid2;
            public Tile pathTL, pathT, pathTR, pathL, pathC1, pathC2, pathR, pathBL, pathB, pathBR;
            public Tile pathInnerTL, pathInnerTR, pathInnerBL, pathInnerBR;
            public Tile iceRockSmall, iceCrystal, winterRockSmall, winterRockMed, fenceH, fencePost, stump;
            public Sprite[] trees;
            public Sprite[] houses;
            public Sprite forgeSnow, forgeFire, bigRock;
        }

        private IceAssetPack BuildOrLoadAssets()
        {
            EnsureFolder(GENERATED_ROOT);
            EnsureFolder(SPRITES_DIR);
            EnsureFolder(TILES_DIR);

            Texture2D biomeTex = LoadRawTexture(BIOME10_PATH);
            Texture2D villageTex = LoadRawTexture(WINTER_VILLAGE_PATH);

            var pack = new IceAssetPack();

            // Biome 10 (256x1632, ô 32x32)
            pack.snowTiles = new[]
            {
                ExtractTile(biomeTex, "Snow_1", 1, 4, 1, 1),
                ExtractTile(biomeTex, "Snow_2", 2, 4, 1, 1),
                ExtractTile(biomeTex, "Snow_3", 5, 4, 1, 1),
                ExtractTile(biomeTex, "Snow_4", 1, 0, 1, 1),
            };

            pack.waterTiles = new[]
            {
                ExtractTile(biomeTex, "IceWater_1", 0, 14, 1, 1),
                ExtractTile(biomeTex, "IceWater_2", 3, 14, 1, 1),
                ExtractTile(biomeTex, "IceWater_3", 4, 14, 1, 1),
            };

            pack.cliffTop = ExtractTile(biomeTex, "Cliff_Top", 1, 3, 1, 1);
            pack.cliffWall1 = ExtractTile(biomeTex, "Cliff_Wall1", 1, 6, 1, 1);
            pack.cliffWall2 = ExtractTile(biomeTex, "Cliff_Wall2", 2, 6, 1, 1);
            pack.cliffWallBot = ExtractTile(biomeTex, "Cliff_WallBot", 1, 7, 1, 1);
            pack.cliffSolid1 = ExtractTile(biomeTex, "Cliff_Solid1", 1, 8, 1, 1);
            pack.cliffSolid2 = ExtractTile(biomeTex, "Cliff_Solid2", 2, 8, 1, 1);

            pack.iceRockSmall = ExtractTile(biomeTex, "IceRock_Small", 0, 2, 1, 1);
            pack.iceCrystal = ExtractTile(biomeTex, "IceCrystal", 1, 2, 1, 1);

            // Winter Village (768x608, ô 32x32) - Đường đất phủ tuyết 14-tile (9-slice + 4 góc lõm trong)
            // Tự động xóa viền nền trắng đục ngoài rìa bằng Flood-Fill để hòa mượt vào nền tuyết Biome 10
            pack.pathTL = ExtractTile(villageTex, "Path_TL", 0, 0, 1, 1, true);
            pack.pathT  = ExtractTile(villageTex, "Path_T",  1, 0, 1, 1, true);
            pack.pathTR = ExtractTile(villageTex, "Path_TR", 2, 0, 1, 1, true);
            pack.pathL  = ExtractTile(villageTex, "Path_L",  0, 1, 1, 1, true);
            pack.pathC1 = ExtractTile(villageTex, "Path_C1", 1, 1, 1, 1, false);
            pack.pathC2 = ExtractTile(villageTex, "Path_C2", 1, 2, 1, 1, false);
            pack.pathR  = ExtractTile(villageTex, "Path_R",  2, 1, 1, 1, true);
            pack.pathBL = ExtractTile(villageTex, "Path_BL", 0, 3, 1, 1, true);
            pack.pathB  = ExtractTile(villageTex, "Path_B",  1, 3, 1, 1, true);
            pack.pathBR = ExtractTile(villageTex, "Path_BR", 2, 3, 1, 1, true);

            // 4 ô góc lõm bên trong cho ngã tư, ngã ba và khúc cua vuông mượt mà
            pack.pathInnerBR = ExtractTile(villageTex, "Path_InnerBR", 4, 2, 1, 1, true);
            pack.pathInnerBL = ExtractTile(villageTex, "Path_InnerBL", 5, 2, 1, 1, true);
            pack.pathInnerTR = ExtractTile(villageTex, "Path_InnerTR", 4, 3, 1, 1, true);
            pack.pathInnerTL = ExtractTile(villageTex, "Path_InnerTL", 5, 3, 1, 1, true);

            pack.winterRockSmall = ExtractTile(villageTex, "WinterRock_Small", 3, 0, 1, 1);
            pack.winterRockMed   = ExtractTile(villageTex, "WinterRock_Med",   3, 1, 1, 1);
            pack.fenceH          = ExtractTile(villageTex, "Fence_H",          20, 1, 1, 1);
            pack.fencePost       = ExtractTile(villageTex, "Fence_Post",       18, 3, 1, 1);
            pack.stump           = ExtractTile(villageTex, "Stump",            19, 3, 1, 1);

            // Multi-tile Props (Pivot đặt ở chân đế để sort & va chạm tự nhiên)
            pack.trees = new[]
            {
                ExtractSprite(villageTex, "Tree_Teal",    6,  0, 4, 4, new Vector2(0.5f, 0.12f)),
                ExtractSprite(villageTex, "Tree_Crimson", 10, 0, 4, 4, new Vector2(0.5f, 0.12f)),
                ExtractSprite(villageTex, "Tree_Autumn",  14, 0, 4, 4, new Vector2(0.5f, 0.12f)),
            };

            pack.houses = new[]
            {
                ExtractSprite(villageTex, "House_SnowRedDoor",    0,  9, 6, 5, new Vector2(0.5f, 0.10f)),
                ExtractSprite(villageTex, "House_SnowPurpleDoor", 12, 9, 6, 5, new Vector2(0.5f, 0.10f)),
                ExtractSprite(villageTex, "House_WarmRoof",       0,  4, 6, 5, new Vector2(0.5f, 0.10f)),
                ExtractSprite(villageTex, "House_WarmDouble",     12, 4, 6, 5, new Vector2(0.5f, 0.10f)),
                ExtractSprite(villageTex, "Tent_IceBlue",         6,  5, 6, 4, new Vector2(0.5f, 0.10f)),
                ExtractSprite(villageTex, "Tent_WarmOrange",      6,  10, 6, 4, new Vector2(0.5f, 0.10f)),
            };

            pack.forgeSnow = ExtractSprite(villageTex, "Forge_Snow", 11, 14, 11, 5, new Vector2(0.5f, 0.10f));
            pack.forgeFire = ExtractSprite(villageTex, "Forge_Fire", 0,  14, 11, 5, new Vector2(0.5f, 0.10f));
            pack.bigRock   = ExtractSprite(villageTex, "WinterRock_Big", 4, 0, 2, 1, new Vector2(0.5f, 0.25f));

            UnityEngine.Object.DestroyImmediate(biomeTex);
            UnityEngine.Object.DestroyImmediate(villageTex);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return pack;
        }

        private Texture2D LoadRawTexture(string assetPath)
        {
            byte[] bytes = File.ReadAllBytes(assetPath);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(bytes);
            return tex;
        }

        private Sprite ExtractSprite(Texture2D src, string name, int col, int rowTopDown, int colsW, int rowsH, Vector2 pivot, int cellSize = 32, bool removeOuterWhiteBg = false)
        {
            string pngPath = $"{SPRITES_DIR}/{name}.png";
            if (!File.Exists(pngPath) || removeOuterWhiteBg)
            {
                int x = col * cellSize;
                int y = src.height - (rowTopDown + rowsH) * cellSize;
                int w = colsW * cellSize;
                int h = rowsH * cellSize;

                Color[] pixels = src.GetPixels(x, y, w, h);
                if (removeOuterWhiteBg)
                {
                    StripOuterWhiteBackground(pixels, w, h);
                }

                Texture2D sub = new Texture2D(w, h, TextureFormat.RGBA32, false);
                sub.SetPixels(pixels);
                sub.Apply();
                File.WriteAllBytes(pngPath, sub.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(sub);

                AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
                var importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 32f;
                    importer.filterMode = FilterMode.Point;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.mipmapEnabled = false;

                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = pivot;
                    importer.SetTextureSettings(settings);

                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
        }

        private void StripOuterWhiteBackground(Color[] pixels, int w, int h)
        {
            bool[] visited = new bool[w * h];
            Queue<Vector2Int> queue = new Queue<Vector2Int>();

            bool IsOuterWhite(Color c)
            {
                return c.a > 0.5f && c.r >= 0.94f && c.g >= 0.96f && c.b >= 0.96f;
            }

            void TryEnqueue(int px, int py)
            {
                if (px < 0 || px >= w || py < 0 || py >= h) return;
                int idx = py * w + px;
                if (visited[idx]) return;
                if (IsOuterWhite(pixels[idx]))
                {
                    visited[idx] = true;
                    queue.Enqueue(new Vector2Int(px, py));
                }
            }

            for (int x = 0; x < w; x++)
            {
                TryEnqueue(x, 0);
                TryEnqueue(x, h - 1);
            }
            for (int y = 0; y < h; y++)
            {
                TryEnqueue(0, y);
                TryEnqueue(w - 1, y);
            }

            while (queue.Count > 0)
            {
                Vector2Int cur = queue.Dequeue();
                pixels[cur.y * w + cur.x] = new Color(0f, 0f, 0f, 0f);
                TryEnqueue(cur.x + 1, cur.y);
                TryEnqueue(cur.x - 1, cur.y);
                TryEnqueue(cur.x, cur.y + 1);
                TryEnqueue(cur.x, cur.y - 1);
            }
        }

        private Tile ExtractTile(Texture2D src, string name, int col, int rowTopDown, int colsW, int rowsH, bool removeOuterWhiteBg = false)
        {
            string tilePath = $"{TILES_DIR}/{name}.asset";
            Sprite sp = ExtractSprite(src, name, col, rowTopDown, colsW, rowsH, new Vector2(0.5f, 0.5f), 32, removeOuterWhiteBg);

            Tile existing = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            if (existing != null)
            {
                if (existing.sprite != sp)
                {
                    existing.sprite = sp;
                    EditorUtility.SetDirty(existing);
                }
                return existing;
            }

            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sp;
            tile.colliderType = Tile.ColliderType.Grid;
            AssetDatabase.CreateAsset(tile, tilePath);
            return tile;
        }

        private void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            string name = Path.GetFileName(path);
            AssetDatabase.CreateFolder(parent, name);
        }

        // =========================================================================
        // 2. THUẬT TOÁN SINH MAP BĂNG (PROCEDURAL ICE KINGDOM)
        // =========================================================================
        private enum CellType
        {
            Snow,
            Wall,
            Water,
            Path,
            Plaza,
            BlockedProp
        }

        private void BuildProceduralMap(IceAssetPack pack)
        {
            System.Random rng = new System.Random(seed);
            float noiseOffsetX = (float)(rng.NextDouble() * 1000.0);
            float noiseOffsetY = (float)(rng.NextDouble() * 1000.0);

            CellType[,] gridData = new CellType[mapWidth, mapHeight];

            // Bước 1: Tạo khung viền vách băng (Wall) dày 3 ô & nền tuyết
            int border = 3;
            for (int x = 0; x < mapWidth; x++)
            {
                for (int y = 0; y < mapHeight; y++)
                {
                    if (x < border || x >= mapWidth - border || y < border || y >= mapHeight - border)
                        gridData[x, y] = CellType.Wall;
                    else
                        gridData[x, y] = CellType.Snow;
                }
            }

            // Bước 2: Sinh hồ nước băng (Water) bằng Perlin Noise ở các góc ngoài trung tâm
            int centerX = mapWidth / 2;
            int plazaY = mapHeight / 2;
            int bossArenaY = mapHeight - 10;
            int spawnY = 7;

            for (int x = border + 1; x < mapWidth - border - 1; x++)
            {
                for (int y = border + 1; y < mapHeight - border - 1; y++)
                {
                    // Chừa vùng trung tâm làng, vùng spawn và đấu trường Boss phía Bắc
                    float distPlaza = Vector2.Distance(new Vector2(x, y), new Vector2(centerX, plazaY));
                    float distBoss = Vector2.Distance(new Vector2(x, y), new Vector2(centerX, bossArenaY));
                    float distSpawn = Vector2.Distance(new Vector2(x, y), new Vector2(centerX, spawnY));
                    if (distPlaza < 11f || distBoss < 9f || distSpawn < 6f) continue;

                    float n = Mathf.PerlinNoise((x + noiseOffsetX) * 0.11f, (y + noiseOffsetY) * 0.11f);
                    if (n > 0.67f)
                    {
                        gridData[x, y] = CellType.Water;
                    }
                }
            }

            // Bước 3: Quy hoạch mạng lưới đường làng phẳng mượt (rộng 4 ô, không ziczac gãy khúc)
            // Sử dụng 14-tile auto-tiling (9-slice + 4 góc lõm trong) nên mọi ngã rẽ đều liền mạch 100%
            int roadW = 4; // Rộng 4 ô giúp nhân vật và quái đi lại thoải mái, nhìn rất đẹp mắt
            int southRoadX = centerX - 2;
            int northOffset = (rng.Next(2) == 0 ? -1 : 1) * rng.Next(4, 9);
            int northRoadX = Mathf.Clamp(centerX + northOffset - 2, border + 8, mapWidth - border - 12);

            // Trục Nam -> Quảng trường trung tâm
            CarveRect(gridData, southRoadX, spawnY - 2, roadW, (plazaY - spawnY) + 3, CellType.Path);

            // Đường nhánh Đông - Tây xuyên qua Quảng trường làng (rộng 4 ô)
            int westEnd = border + 6;
            int eastEnd = mapWidth - border - 6;
            CarveRect(gridData, westEnd, plazaY - 2, eastEnd - westEnd, roadW, CellType.Path);

            // Trục Quảng trường -> Khúc rẽ vuông mềm -> Đấu trường Boss phía Bắc
            int midNorthY = (plazaY + bossArenaY) / 2;
            CarveRect(gridData, northRoadX, plazaY - 2, roadW, (midNorthY - plazaY) + roadW, CellType.Path);
            int minX = Mathf.Min(northRoadX, southRoadX);
            int maxX = Mathf.Max(northRoadX, southRoadX) + roadW;
            CarveRect(gridData, minX, midNorthY, maxX - minX, roadW, CellType.Path);
            CarveRect(gridData, southRoadX, midNorthY, roadW, (bossArenaY - midNorthY) + 2, CellType.Path);

            // Quảng trường trung tâm & Đấu trường Boss phía Bắc (rộng rãi, bo góc hoàn hảo)
            CarveRect(gridData, centerX - 5, plazaY - 4, 10, 8, CellType.Plaza);
            CarveRect(gridData, centerX - 6, bossArenaY - 4, 12, 8, CellType.Plaza);

            // Bước 3.5: Tạo lớp đệm tuyết an toàn (ít nhất 3 ô) giữa đường đi và hồ nước băng
            // để hồ nước không bao giờ cắt sát vào viền đường đi
            for (int x = border; x < mapWidth - border; x++)
            {
                for (int y = border; y < mapHeight - border; y++)
                {
                    if (gridData[x, y] != CellType.Water) continue;
                    if (HasWithinRadius(gridData, x, y, 3, CellType.Path) || HasWithinRadius(gridData, x, y, 3, CellType.Plaza))
                    {
                        gridData[x, y] = CellType.Snow;
                    }
                }
            }

            // =========================================================================
            // 3. TẠO HIERARCHY TILEMAP TRONG SCENE
            // =========================================================================
            GameObject root = new GameObject(MAP_ROOT_NAME);
            Undo.RegisterCreatedObjectUndo(root, "Generate Ice Kingdom Map");

            GameObject gridObj = new GameObject("Grid");
            gridObj.transform.SetParent(root.transform);
            Grid gridComp = gridObj.AddComponent<Grid>();
            gridComp.cellSize = new Vector3(1f, 1f, 0f);

            Tilemap groundMap = CreateTilemapLayer(gridObj, "Ground_Snow", -4, false);
            Tilemap waterMap  = CreateTilemapLayer(gridObj, "IceWater_Collider", -3, true);
            Tilemap pathMap   = CreateTilemapLayer(gridObj, "Path_Village", -2, false);
            Tilemap wallMap   = CreateTilemapLayer(gridObj, "Walls_IceCliff", -1, true);
            Tilemap decorMap  = CreateTilemapLayer(gridObj, "Decor_Rocks", 0, true);

            // Vẽ toàn bộ nền tuyết + hồ băng + vách núi băng + đường đi
            for (int x = 0; x < mapWidth; x++)
            {
                for (int y = 0; y < mapHeight; y++)
                {
                    Vector3Int pos = new Vector3Int(x, y, 0);

                    // Nền tuyết luôn phủ toàn bản đồ
                    float sn = Mathf.PerlinNoise((x + noiseOffsetX) * 0.25f, (y + noiseOffsetY) * 0.25f);
                    int snowIdx = Mathf.Clamp(Mathf.FloorToInt(sn * pack.snowTiles.Length), 0, pack.snowTiles.Length - 1);
                    groundMap.SetTile(pos, pack.snowTiles[snowIdx]);

                    CellType cell = gridData[x, y];
                    if (cell == CellType.Wall)
                    {
                        bool isInnerBottomEdge = (y == mapHeight - border) && (x >= border && x < mapWidth - border);
                        if (isInnerBottomEdge)
                            wallMap.SetTile(pos, (x % 2 == 0) ? pack.cliffWall1 : pack.cliffWall2);
                        else if (y == mapHeight - border - 1)
                            wallMap.SetTile(pos, pack.cliffWallBot);
                        else
                            wallMap.SetTile(pos, ((x + y) % 2 == 0) ? pack.cliffSolid1 : pack.cliffSolid2);
                    }
                    else if (cell == CellType.Water)
                    {
                        int wIdx = (x + y + rng.Next(2)) % pack.waterTiles.Length;
                        waterMap.SetTile(pos, pack.waterTiles[wIdx]);
                    }
                    else if (cell == CellType.Path || cell == CellType.Plaza)
                    {
                        pathMap.SetTile(pos, PickPathTile9Slice(gridData, x, y, pack, rng));
                    }
                }
            }

            // =========================================================================
            // 4. ĐẶT CÁC CÔNG TRÌNH LÀNG TUYẾT, CÂY CỔ THỤ, ĐÁ & ĐÈN
            // =========================================================================
            GameObject propsParent = new GameObject("Village_Props");
            propsParent.transform.SetParent(root.transform);

            // 4.1 Đặt Xưởng rèn lớn (Forge) phía trên Quảng trường làng hoặc gần đấu trường
            PlaceStructureIfFree(gridData, propsParent, "Winter_Forge", pack.forgeFire,
                centerX - 14, plazaY + 4, 11, 4, new Vector2(8.5f, 1.8f), new Vector2(0f, 1.1f), addIceLighting);

            // 4.2 Đặt các ngôi nhà & lều làng tuyết (hỗ trợ tối đa 20 ngôi nhà, tự động rải gọn dọc đường & khu dân cư)
            List<Vector2Int> candidateHouseSpots = new List<Vector2Int>
            {
                // Hai bên trục đường Nam & Quảng trường
                new Vector2Int(centerX - 11, plazaY - 9),
                new Vector2Int(centerX + 6,  plazaY - 9),
                new Vector2Int(centerX + 7,  plazaY + 5),
                new Vector2Int(centerX - 12, spawnY + 1),
                new Vector2Int(centerX + 7,  spawnY + 1),
                new Vector2Int(centerX - 12, spawnY + 9),
                new Vector2Int(centerX + 7,  spawnY + 9),
                // Dọc đường nhánh Tây & Đông
                new Vector2Int(centerX - 19, plazaY + 4),
                new Vector2Int(centerX - 19, plazaY - 8),
                new Vector2Int(centerX + 15, plazaY + 4),
                new Vector2Int(centerX + 15, plazaY - 8),
                new Vector2Int(centerX - 27, plazaY + 4),
                new Vector2Int(centerX - 27, plazaY - 8),
                new Vector2Int(centerX + 23, plazaY + 4),
                new Vector2Int(centerX + 23, plazaY - 8),
                // Hai bên khu vực phía Bắc hướng lên Đấu trường Boss
                new Vector2Int(centerX - 15, bossArenaY - 8),
                new Vector2Int(centerX + 10, bossArenaY - 8),
                new Vector2Int(centerX - 22, bossArenaY - 2),
                new Vector2Int(centerX + 16, bossArenaY - 2),
                new Vector2Int(centerX - 20, spawnY + 5),
                new Vector2Int(centerX + 16, spawnY + 5),
            };

            int placedHouses = 0;
            int footW = 6;
            int footH = 4;

            // Pha 1: Ưu tiên đặt tại các vị trí quy hoạch đẹp dọc đường làng
            for (int i = 0; i < candidateHouseSpots.Count && placedHouses < houseCount; i++)
            {
                Vector2Int spot = candidateHouseSpots[i];
                Sprite houseSprite = pack.houses[(placedHouses + seed) % pack.houses.Length];

                if (PlaceStructureIfFree(gridData, propsParent, $"WinterHouse_{placedHouses + 1}", houseSprite,
                    spot.x, spot.y, footW, footH, new Vector2(4.6f, 1.8f), new Vector2(0f, 1.0f), addIceLighting))
                {
                    // Đánh dấu thêm 1 ô đệm xung quanh để các ngôi nhà không dính sát vào nhau
                    MarkArea(gridData, spot.x - 1, spot.y - 1, footW + 2, footH + 2, CellType.BlockedProp);
                    placedHouses++;
                }
            }

            // Pha 2: Nếu vẫn chưa đủ số nhà người dùng chọn (10-20), tự động tìm thêm bãi đất tuyết trống trên bản đồ
            int maxAttempts = 500;
            while (placedHouses < houseCount && maxAttempts-- > 0)
            {
                int rx = rng.Next(border + 2, Mathf.Max(border + 3, mapWidth - border - footW - 2));
                int ry = rng.Next(border + 2, Mathf.Max(border + 3, mapHeight - border - footH - 2));

                if (!IsAreaClear(gridData, rx - 1, ry - 1, footW + 2, footH + 2))
                    continue;

                Sprite houseSprite = pack.houses[(placedHouses + seed) % pack.houses.Length];
                if (PlaceStructureIfFree(gridData, propsParent, $"WinterHouse_{placedHouses + 1}", houseSprite,
                    rx, ry, footW, footH, new Vector2(4.6f, 1.8f), new Vector2(0f, 1.0f), addIceLighting))
                {
                    MarkArea(gridData, rx - 1, ry - 1, footW + 2, footH + 2, CellType.BlockedProp);
                    placedHouses++;
                }
            }

            // 4.3 Rải cây cổ thụ mùa đông
            GameObject treesParent = new GameObject("Winter_Trees");
            treesParent.transform.SetParent(root.transform);

            for (int x = border + 2; x < mapWidth - border - 4; x += 2)
            {
                for (int y = border + 2; y < mapHeight - border - 4; y += 2)
                {
                    if (rng.NextDouble() > treeDensity * 3.2) continue;
                    if (!IsAreaClear(gridData, x - 1, y - 1, 4, 4)) continue;

                    Sprite treeSp = pack.trees[rng.Next(pack.trees.Length)];
                    GameObject treeObj = CreatePropObject(
                        $"WinterTree_{x}_{y}", treeSp, treesParent.transform,
                        new Vector3(x + 1f, y + 0.5f, 0f), 1,
                        new Vector2(1.3f, 0.9f), new Vector2(0f, 0.45f));

                    MarkArea(gridData, x, y, 2, 2, CellType.BlockedProp);
                }
            }

            // 4.4 Rải đá tảng, tinh thể băng & hàng rào gỗ nhỏ
            for (int x = border + 1; x < mapWidth - border - 1; x++)
            {
                for (int y = border + 1; y < mapHeight - border - 1; y++)
                {
                    if (gridData[x, y] != CellType.Snow) continue;
                    if (rng.NextDouble() > rockDensity) continue;

                    // Không đặt quá sát đường đi để tránh vướng lối đi hẹp
                    if (HasAdjacent(gridData, x, y, CellType.Path)) continue;

                    int roll = rng.Next(100);
                    Tile decorTile = roll < 30 ? pack.iceCrystal :
                                     roll < 55 ? pack.iceRockSmall :
                                     roll < 78 ? pack.winterRockSmall :
                                     roll < 92 ? pack.winterRockMed : pack.stump;

                    decorMap.SetTile(new Vector3Int(x, y, 0), decorTile);
                    gridData[x, y] = CellType.BlockedProp;
                }
            }

            // Đặt điểm đánh dấu Spawn & Boss Arena để người dùng dễ kéo Player / Boss vào
            CreateMarker(root.transform, "Player_SpawnPoint", new Vector3(centerX + 0.5f, spawnY + 0.5f, 0f));
            CreateMarker(root.transform, "Boss_ArenaCenter", new Vector3(centerX + 0.5f, bossArenaY + 0.5f, 0f));

            // =========================================================================
            // 5. HIỆU ỨNG TUYẾT RƠI, ÁNH SÁNG URP 2D VÀ CAMERA CONFINER
            // =========================================================================
            if (addSnowfall)
                CreateSnowfallParticles(root.transform);

            if (addIceLighting)
                CreateIceGlobalLight(root.transform);

            if (addCameraConfiner)
                CreateCameraConfiner(root.transform);

            // Căn chỉnh SceneView camera nhìn thẳng vào trung tâm bản đồ
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(new Vector3(mapWidth * 0.5f, mapHeight * 0.5f, 0f));
            }
        }

        private Tilemap CreateTilemapLayer(GameObject gridObj, string layerName, int sortingOrder, bool withCollider)
        {
            GameObject go = new GameObject(layerName);
            go.transform.SetParent(gridObj.transform);
            go.layer = 0; // Default layer -> Quái FSM (obstacleLayer = Default) tự động né được!

            Tilemap tm = go.AddComponent<Tilemap>();
            TilemapRenderer renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = sortingOrder;

            if (withCollider)
            {
                Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Static;

                TilemapCollider2D tmCol = go.AddComponent<TilemapCollider2D>();
                tmCol.usedByComposite = true;

                CompositeCollider2D compCol = go.AddComponent<CompositeCollider2D>();
                compCol.geometryType = CompositeCollider2D.GeometryType.Polygons;
            }

            return tm;
        }

        private Tile PickPathTile9Slice(CellType[,] grid, int x, int y, IceAssetPack pack, System.Random rng)
        {
            bool up    = IsWalkablePath(grid, x, y + 1);
            bool down  = IsWalkablePath(grid, x, y - 1);
            bool left  = IsWalkablePath(grid, x - 1, y);
            bool right = IsWalkablePath(grid, x + 1, y);

            // 1. Các góc ngoài và cạnh viền ngoài
            if (!up && !left) return pack.pathTL;
            if (!up && !right) return pack.pathTR;
            if (!down && !left) return pack.pathBL;
            if (!down && !right) return pack.pathBR;
            if (!up) return pack.pathT;
            if (!down) return pack.pathB;
            if (!left) return pack.pathL;
            if (!right) return pack.pathR;

            // 2. Các góc lõm bên trong (tại ngã tư, ngã ba, góc quảng trường, khúc cua vuông)
            bool upLeft    = IsWalkablePath(grid, x - 1, y + 1);
            bool upRight   = IsWalkablePath(grid, x + 1, y + 1);
            bool downLeft  = IsWalkablePath(grid, x - 1, y - 1);
            bool downRight = IsWalkablePath(grid, x + 1, y - 1);

            if (!downRight) return pack.pathInnerBR;
            if (!downLeft)  return pack.pathInnerBL;
            if (!upRight)   return pack.pathInnerTR;
            if (!upLeft)    return pack.pathInnerTL;

            // 3. Lòng đường bên trong (chấm tuyết nhẹ ngẫu nhiên cho tự nhiên)
            return (rng.Next(5) == 0) ? pack.pathC1 : pack.pathC2;
        }

        private bool HasWithinRadius(CellType[,] grid, int cx, int cy, int radius, CellType target)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    int nx = cx + dx;
                    int ny = cy + dy;
                    if (nx >= 0 && nx < mapWidth && ny >= 0 && ny < mapHeight && grid[nx, ny] == target)
                        return true;
                }
            }
            return false;
        }

        private bool IsWalkablePath(CellType[,] grid, int x, int y)
        {
            if (x < 0 || x >= mapWidth || y < 0 || y >= mapHeight) return false;
            return grid[x, y] == CellType.Path || grid[x, y] == CellType.Plaza;
        }

        private void CarveRect(CellType[,] grid, int startX, int startY, int w, int h, CellType type)
        {
            for (int x = startX; x < startX + w; x++)
            {
                for (int y = startY; y < startY + h; y++)
                {
                    if (x >= 3 && x < mapWidth - 3 && y >= 3 && y < mapHeight - 3)
                        grid[x, y] = type;
                }
            }
        }

        private bool IsAreaClear(CellType[,] grid, int startX, int startY, int w, int h)
        {
            if (startX < 3 || startY < 3 || startX + w >= mapWidth - 3 || startY + h >= mapHeight - 3)
                return false;

            for (int x = startX; x < startX + w; x++)
            {
                for (int y = startY; y < startY + h; y++)
                {
                    if (grid[x, y] != CellType.Snow)
                        return false;
                }
            }
            return true;
        }

        private void MarkArea(CellType[,] grid, int startX, int startY, int w, int h, CellType type)
        {
            for (int x = startX; x < startX + w; x++)
                for (int y = startY; y < startY + h; y++)
                    if (x >= 0 && x < mapWidth && y >= 0 && y < mapHeight)
                        grid[x, y] = type;
        }

        private bool HasAdjacent(CellType[,] grid, int x, int y, CellType target)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && nx < mapWidth && ny >= 0 && ny < mapHeight && grid[nx, ny] == target)
                        return true;
                }
            return false;
        }

        private bool PlaceStructureIfFree(
            CellType[,] grid, GameObject parent, string objName, Sprite sprite,
            int startX, int startY, int footW, int footH,
            Vector2 colliderSize, Vector2 colliderOffset, bool addWarmLamp)
        {
            if (!IsAreaClear(grid, startX, startY, footW, footH))
                return false;

            Vector3 worldPos = new Vector3(startX + footW * 0.5f, startY + 0.5f, 0f);
            GameObject go = CreatePropObject(objName, sprite, parent.transform, worldPos, 1, colliderSize, colliderOffset);

            if (addWarmLamp)
            {
                GameObject lamp = new GameObject("WarmWindowLight");
                lamp.transform.SetParent(go.transform);
                lamp.transform.localPosition = new Vector3(0f, 0.8f, 0f);
                Light2D pointLight = lamp.AddComponent<Light2D>();
                pointLight.lightType = Light2D.LightType.Point;
                pointLight.color = new Color(1f, 0.78f, 0.45f, 1f);
                pointLight.intensity = 1.15f;
                pointLight.pointLightOuterRadius = 4.5f;
                pointLight.pointLightInnerRadius = 0.8f;
            }

            MarkArea(grid, startX, startY, footW, footH, CellType.BlockedProp);
            return true;
        }

        private GameObject CreatePropObject(string name, Sprite sprite, Transform parent, Vector3 pos, int sortingOrder, Vector2 colSize, Vector2 colOffset)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.layer = 0; // Default -> Quái FSM tự né vật cản

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = colSize;
            col.offset = colOffset;

            return go;
        }

        private void CreateMarker(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
        }

        private void CreateSnowfallParticles(Transform parent)
        {
            GameObject snowObj = new GameObject("Snowfall_VFX");
            snowObj.transform.SetParent(parent);
            snowObj.transform.position = new Vector3(mapWidth * 0.5f, mapHeight + 2f, 0f);

            ParticleSystem ps = snowObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 14f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new Color(0.92f, 0.97f, 1f, 0.85f);
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;

            var emission = ps.emission;
            emission.rateOverTime = 45f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(mapWidth + 10f, 1f, 1f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.4f);
            velocity.y = new ParticleSystem.MinMaxCurve(-2.5f, -1.5f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var psRenderer = snowObj.GetComponent<ParticleSystemRenderer>();
            psRenderer.sortingOrder = 10;
            Material defaultSpriteMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            if (defaultSpriteMat != null)
            {
                psRenderer.sharedMaterial = defaultSpriteMat;
            }
        }

        private void CreateIceGlobalLight(Transform parent)
        {
            GameObject lightObj = new GameObject("Ice_GlobalLight2D");
            lightObj.transform.SetParent(parent);

            Light2D globalLight = lightObj.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = new Color(0.78f, 0.90f, 1f, 1f); // Tông xanh băng dịu mắt
            globalLight.intensity = 0.85f;
        }

        private void CreateCameraConfiner(Transform parent)
        {
            GameObject confinerObj = new GameObject("Confinder");
            confinerObj.transform.SetParent(parent);
            confinerObj.tag = "Confinder"; // Khớp chính xác tag của dự án

            PolygonCollider2D poly = confinerObj.AddComponent<PolygonCollider2D>();
            poly.isTrigger = true;
            poly.SetPath(0, new[]
            {
                new Vector2(1f, 1f),
                new Vector2(mapWidth - 1f, 1f),
                new Vector2(mapWidth - 1f, mapHeight - 1f),
                new Vector2(1f, mapHeight - 1f)
            });
        }
    }
}
