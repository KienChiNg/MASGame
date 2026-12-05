using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace MASGame.EditorTools
{
    /// <summary>
    /// Cấu hình import cho pixel-art trong Assets/Art/Habblaud:
    /// Sprite, 16 PPU, Point filter, không nén; pivot = điểm chạm sàn (từ _pivots.json);
    /// sàn/tường dùng FullRect + Repeat để vẽ dạng Tiled; sprite sheet nhân vật được cắt theo Characters/_sheet.json.
    /// </summary>
    public class HabblaudArtImporter : AssetPostprocessor
    {
        public const string Root = "Assets/Art/Habblaud/";
        public const int PixelsPerUnit = 16;

        [Serializable] class PivotItem { public string path; public int w, h, ax, ay; }
        [Serializable] class PivotList { public PivotItem[] items; }
        [Serializable] class SheetRow { public string name; public int frames; public int frameMs; }
        [Serializable] class SheetInfo { public int cellW, cellH, pivotX, pivotY, cols; public SheetRow[] rows; }

        static Dictionary<string, PivotItem> s_pivots;

        static Dictionary<string, PivotItem> Pivots
        {
            get
            {
                if (s_pivots != null) return s_pivots;
                s_pivots = new Dictionary<string, PivotItem>();
                var file = Root + "_pivots.json";
                if (File.Exists(file))
                    foreach (var it in JsonUtility.FromJson<PivotList>(File.ReadAllText(file)).items)
                        s_pivots[Root + it.path] = it;
                return s_pivots;
            }
        }

        static SheetInfo LoadSheet()
        {
            var file = Root + "Characters/_sheet.json";
            return File.Exists(file) ? JsonUtility.FromJson<SheetInfo>(File.ReadAllText(file)) : null;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root, StringComparison.Ordinal)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spritePixelsPerUnit = PixelsPerUnit;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.maxTextureSize = 2048;

            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);

            bool tiled = assetPath.Contains("/Floors/") || assetPath.Contains("/Walls/");
            bool sheet = assetPath.Contains("/Characters/");

            // spriteMode nằm trong settings: SetTextureSettings sẽ ghi đè spriteImportMode nếu không đặt ở đây.
            if (sheet)
            {
                settings.spriteMode = (int)SpriteImportMode.Multiple;
                settings.spriteMeshType = SpriteMeshType.FullRect;
            }
            else
            {
                settings.spriteMode = (int)SpriteImportMode.Single;
                settings.spriteMeshType = tiled ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
                settings.wrapMode = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                if (Pivots.TryGetValue(assetPath, out var p) && p.w > 0 && p.h > 0)
                    settings.spritePivot = new Vector2((float)p.ax / p.w, (float)(p.h - p.ay) / p.h);
                else
                    settings.spritePivot = tiled ? new Vector2(0f, 1f) : new Vector2(0.5f, 0f); // sàn/tường: góc trên-trái
            }
            ti.SetTextureSettings(settings);
        }

        [MenuItem("MASGame/Art/Reimport Habblaud Art")]
        public static void ReimportAll()
        {
            s_pivots = null;
            AssetDatabase.ImportAsset(Root.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            SliceCharacterSheets();
        }

        [MenuItem("MASGame/Art/Slice Character Sheets")]
        public static void SliceCharacterSheets()
        {
            var info = LoadSheet();
            if (info == null) { Debug.LogError("Thiếu Characters/_sheet.json"); return; }

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "Characters" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                var id = Path.GetFileNameWithoutExtension(path);

                var provider = factory.GetSpriteEditorDataProviderFromObject(ti);
                provider.InitSpriteEditorDataProvider();
                var old = new Dictionary<string, GUID>();
                foreach (var r in provider.GetSpriteRects()) old[r.name] = r.spriteID;

                int texH = info.rows.Length * info.cellH;
                var pivot = new Vector2((float)info.pivotX / info.cellW, (float)(info.cellH - info.pivotY) / info.cellH);
                var rects = new List<SpriteRect>();
                for (int ri = 0; ri < info.rows.Length; ri++)
                {
                    var row = info.rows[ri];
                    for (int f = 0; f < row.frames; f++)
                    {
                        var name = $"{id}_{row.name}_{f}";
                        rects.Add(new SpriteRect
                        {
                            name = name,
                            spriteID = old.TryGetValue(name, out var g) ? g : GUID.Generate(),
                            rect = new Rect(f * info.cellW, texH - (ri + 1) * info.cellH, info.cellW, info.cellH),
                            alignment = SpriteAlignment.Custom,
                            pivot = pivot,
                        });
                    }
                }
                provider.SetSpriteRects(rects.ToArray());
                var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                if (names != null)
                {
                    var pairs = new List<SpriteNameFileIdPair>();
                    foreach (var r in rects) pairs.Add(new SpriteNameFileIdPair(r.name, r.spriteID));
                    names.SetNameFileIdPairs(pairs);
                }
                provider.Apply();
                ti.SaveAndReimport();
                count++;
            }
            Debug.Log($"[HabblaudArt] Đã cắt {count} sprite sheet nhân vật ({info.rows.Length} hàng animation).");
        }
    }
}
