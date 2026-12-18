using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Jakeventure.EditorTools
{
    public static class CheckpointPrefabBuilder
    {
        private const string CHECKPOINT_ASSET_ROOT = "Assets/SpriteMap/checkpoint";
        private const string PREFAB_OUTPUT_PATH = "Assets/Prefab/Checkpoint.prefab";

        [MenuItem("Tools/Jakeventure/Create Checkpoint Prefab")]
        public static void BuildCheckpointPrefab()
        {
            if (!Directory.Exists(CHECKPOINT_ASSET_ROOT))
            {
                EditorUtility.DisplayDialog("Thiếu thư mục Checkpoint", $"Không tìm thấy thư mục:\n{CHECKPOINT_ASSET_ROOT}", "OK");
                return;
            }

            Sprite inactiveSp = LoadAndConfigureSingle($"{CHECKPOINT_ASSET_ROOT}/inactive/000.png");
            Sprite[] activateFrames = LoadAndConfigureFolder($"{CHECKPOINT_ASSET_ROOT}/activate");
            Sprite[] activeFrames = LoadAndConfigureFolder($"{CHECKPOINT_ASSET_ROOT}/active");

            if (inactiveSp == null)
            {
                EditorUtility.DisplayDialog("Lỗi Sprite", "Không nạp được sprite tại Assets/SpriteMap/checkpoint/inactive/000.png", "OK");
                return;
            }

            GameObject root = new GameObject("Checkpoint");
            root.layer = 0; // Default

            SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = inactiveSp;
            sr.sortingOrder = 1;

            // Collider thân bia đá (không cho nhân vật đi xuyên qua chân bia)
            BoxCollider2D solidCol = root.AddComponent<BoxCollider2D>();
            solidCol.isTrigger = false;
            solidCol.size = new Vector2(0.85f, 0.45f);
            solidCol.offset = new Vector2(0f, 0.25f);

            // Vùng Trigger tương tác rộng xung quanh bia đá
            CircleCollider2D triggerCol = root.AddComponent<CircleCollider2D>();
            triggerCol.isTrigger = true;
            triggerCol.radius = 1.65f;
            triggerCol.offset = new Vector2(0f, 0.5f);

            // Ánh sáng xanh ngọc phát ra từ bia đá cổ ngữ
            Light2D light = root.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = new Color(0.28f, 0.96f, 0.68f, 1f);
            light.intensity = 0.5f;
            light.pointLightInnerRadius = 0.4f;
            light.pointLightOuterRadius = 3.5f;

            Checkpoint cp = root.AddComponent<Checkpoint>();
            cp.interactKey = KeyCode.E;
            cp.inactiveSprite = inactiveSp;
            cp.activateFrames = activateFrames;
            cp.activeFrames = activeFrames;
            cp.checkpointLight = light;

            if (!AssetDatabase.IsValidFolder("Assets/Prefab"))
                AssetDatabase.CreateFolder("Assets", "Prefab");

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PREFAB_OUTPUT_PATH);
            Object.DestroyImmediate(root);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = savedPrefab;
            EditorGUIUtility.PingObject(savedPrefab);

            Debug.Log($"<color=lime>[CheckpointPrefabBuilder]</color> Đã tạo xong Prefab Checkpoint tại: {PREFAB_OUTPUT_PATH}! Bạn có thể kéo thả trực tiếp vào bất kỳ Map nào.");
        }

        private static Sprite[] LoadAndConfigureFolder(string folderPath)
        {
            if (!Directory.Exists(folderPath)) return new Sprite[0];
            string[] files = Directory.GetFiles(folderPath, "*.png").OrderBy(f => f).ToArray();
            List<Sprite> list = new List<Sprite>();
            foreach (string f in files)
            {
                Sprite sp = LoadAndConfigureSingle(f.Replace("\\", "/"));
                if (sp != null) list.Add(sp);
            }
            return list.ToArray();
        }

        private static Sprite LoadAndConfigureSingle(string assetPath)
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

                var settings = new TextureImporterSettings();
                imp.ReadTextureSettings(settings);
                if (settings.spriteAlignment != (int)SpriteAlignment.Custom || Vector2.Distance(settings.spritePivot, new Vector2(0.5f, 0.12f)) > 0.01f)
                {
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = new Vector2(0.5f, 0.12f);
                    imp.SetTextureSettings(settings);
                    dirty = true;
                }

                if (dirty) imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }
    }
}
