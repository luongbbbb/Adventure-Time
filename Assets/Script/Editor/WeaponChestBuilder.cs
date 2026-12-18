using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Jakeventure.EditorTools
{
    public static class WeaponChestBuilder
    {
        private const string CLOSED_PATH = "Assets/Resources/Weapons/chest_closed.png";
        private const string OPEN_PATH   = "Assets/Resources/Weapons/chest_open.png";
        private const string PREFAB_PATH = "Assets/Prefab/WhiteSwordChest.prefab";

        [MenuItem("Tools/Jakeventure/Create White Sword Chest Prefab", false, 50)]
        public static void CreateWhiteSwordChestPrefab()
        {
            Sprite closedSp = ConfigureAndLoad(CLOSED_PATH);
            Sprite openSp   = ConfigureAndLoad(OPEN_PATH);

            if (closedSp == null || openSp == null)
            {
                EditorUtility.DisplayDialog("Thiếu Sprite Rương", "Không tìm thấy chest_closed.png hoặc chest_open.png trong Assets/Resources/Weapons/", "OK");
                return;
            }

            GameObject root = new GameObject("WhiteSwordChest");
            root.layer = 0;

            SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = closedSp;
            sr.sortingOrder = 1;

            BoxCollider2D solidCol = root.AddComponent<BoxCollider2D>();
            solidCol.isTrigger = false;
            solidCol.size = new Vector2(0.95f, 0.55f);
            solidCol.offset = new Vector2(0f, 0.3f);

            CircleCollider2D triggerCol = root.AddComponent<CircleCollider2D>();
            triggerCol.isTrigger = true;
            triggerCol.radius = 1.6f;
            triggerCol.offset = new Vector2(0f, 0.45f);

            Light2D light = root.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = new Color(1f, 0.88f, 0.42f, 1f);
            light.intensity = 1.25f;
            light.pointLightInnerRadius = 0.3f;
            light.pointLightOuterRadius = 3.2f;

            WeaponChest chest = root.AddComponent<WeaponChest>();
            chest.rewardWeapon = WeaponType.WhiteSword;
            chest.interactKey = KeyCode.E;
            chest.closedSprite = closedSp;
            chest.openSprite = openSp;
            chest.chestLight = light;

            if (!AssetDatabase.IsValidFolder("Assets/Prefab"))
                AssetDatabase.CreateFolder("Assets", "Prefab");

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
            UnityEngine.Object.DestroyImmediate(root);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = saved;
            EditorGUIUtility.PingObject(saved);

            Debug.Log($"<color=yellow>[WeaponChestBuilder]</color> Đã tạo xong Prefab Rương Kiếm Trắng tại: {PREFAB_PATH}! Hãy kéo thả vào Map Nhà Cây (SampleScene).");
        }

        private static Sprite ConfigureAndLoad(string assetPath)
        {
            if (!File.Exists(assetPath)) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                bool dirty = false;
                if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
                if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (Mathf.Abs(imp.spritePixelsPerUnit - 24f) > 0.01f) { imp.spritePixelsPerUnit = 24f; dirty = true; }
                if (imp.filterMode != FilterMode.Point) { imp.filterMode = FilterMode.Point; dirty = true; }
                if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }
    }
}
