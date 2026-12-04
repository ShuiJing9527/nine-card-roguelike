// Unity batch authoring entry point. Copy into the isolated project's Assets/Editor.
using System;
using System.IO;
using System.Linq;
using Qiling;
using UnityEditor;
using UnityEngine;

public static class AuthorOrderlandsFrames
{
    const string Theme = "Assets/Presentation/OrderlandsDaylight";
    const string Cels = Theme + "/SpriteCels";

    [Serializable] sealed class Manifest { public Strip[] strips; }
    [Serializable] sealed class Strip { public string group, key; public float launchX, launchY; public Frame[] frames; }
    [Serializable] sealed class Frame { public string file; public float seconds, pivotX, pivotY, ppu; }
    static Material paper;

    public static void Run()
    {
        var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Cels + "/manifest.json"));
        var imported = manifest.strips.SelectMany(strip => strip.frames).ToArray();
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var frame in imported)
            {
                string path = Cels + "/" + frame.file;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                var pivot = new Vector2(frame.pivotX, frame.pivotY);
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single
                    && settings.spriteAlignment == (int)SpriteAlignment.Custom && settings.spritePivot == pivot
                    && Mathf.Approximately(importer.spritePixelsPerUnit, frame.ppu)
                    && importer.textureCompression == TextureImporterCompression.Uncompressed) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                settings.spriteMeshType = SpriteMeshType.Tight;
                importer.SetTextureSettings(settings);
                importer.spritePixelsPerUnit = frame.ppu;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }

        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        string materialPath = Cels + "/Cel Paper.mat";
        paper = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (paper == null) { paper = new Material(shader); AssetDatabase.CreateAsset(paper, materialPath); }
        var books = manifest.strips.GroupBy(strip => strip.group).ToDictionary(group => group.Key, group =>
        {
            string path = Cels + "/" + group.Key + ".asset";
            var book = AssetDatabase.LoadAssetAtPath<PaperSpriteBook>(path);
            if (book == null) { book = ScriptableObject.CreateInstance<PaperSpriteBook>(); AssetDatabase.CreateAsset(book, path); }
            book.strips = group.Select(strip => new PaperSpriteBook.Strip
            {
                key = strip.key,
                launchPoint = new Vector2(strip.launchX, strip.launchY),
                frames = strip.frames.Select(frame =>
                {
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Cels + "/" + frame.file);
                    if (sprite == null) throw new InvalidDataException("Missing sprite " + frame.file);
                    return new PaperSpriteBook.Frame { sprite = sprite, seconds = frame.seconds };
                }).ToArray()
            }).ToArray();
            EditorUtility.SetDirty(book);
            return book;
        });

        Unit("HunterSpirit", books["Hunter"], false, .38f);
        Unit("CommonSlime", books["Common"], false, 1.02f);
        Unit("PrismSlime", books["Prism"], true, 2.1f);
        Stage(books["Stage"]);
        Effects(books["Effects"]);
        Bind("HunterMotion", "draw", "loose", "lower");
        Bind("PiercingMotion", "heavy", "loose-heavy", "lower");
        Bind("SweepMotion", "fan", "loose-fan", "lower");
        Bind("WardMotion", "ward", "", "support-return");
        Bind("SidestepMotion", "dodge-ready", "", "support-return");
        Bind("DispelMotion", "dispel", "", "support-return");
        Bind("VenomMotion", "poison", "loose", "lower");
        Bind("DisruptionMotion", "snap", "loose-snap", "lower");
        Bind("FocusMotion", "focus", "", "focus-return");
        Bind("CommonMotion", "crouch", "", "");
        Bind("PrismMotion", "crouch", "", "");
        Bind("PrismGatherMotion", "gather", "", "gather-return");
        Bind("PrismShotMotion", "blue", "", "blue-return");
        AssetDatabase.SaveAssets();
        Debug.Log($"ORDERLANDS_FRAME_ASSETS {manifest.strips.Length} strips, {imported.Length} transparent PNGs");
    }

    static void Unit(string name, PaperSpriteBook book, bool rainbow, float offset)
    {
        string path = Theme + "/" + name + ".prefab";
        Edit(path, root =>
        {
            var unit = root.GetComponent<UnitPresentation>();
            var player = root.GetComponent<PaperSpritePlayer>();
            if (player == null) player = root.AddComponent<PaperSpritePlayer>();
            var art = unit.visualRoot.Find("Painted cels");
            if (art == null)
            {
                art = new GameObject("Painted cels").transform;
                art.SetParent(unit.visualRoot, false);
            }
            art.localPosition = unit.groundAnchor.localPosition;
            var renderer = art.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = art.gameObject.AddComponent<SpriteRenderer>();
            foreach (var source in unit.visualRoot.GetComponentsInChildren<SpriteRenderer>(true))
                if (source != renderer && source != unit.contactShadow) source.enabled = false;
            if (unit.paperBow != null) unit.paperBow.enabled = false;
            unit.paperBow = null;
            unit.headRenderer = null;
            renderer.sortingOrder = 3;
            renderer.sharedMaterial = paper;
            renderer.sprite = book.Find(rainbow ? "0-idle" : "idle").frames[0].sprite;
            unit.spriteRenderer = renderer;
            unit.sprite = renderer.sprite;
            unit.painted = player;
            player.book = book;
            player.artwork = renderer;
            player.rainbow = rainbow;
            player.idleOffset = offset;
            // The old shader remains on its disabled reference artist rig. Its component
            // still provides action-rail tint and transition timing from engine snapshots.
            var options = new SerializedObject(unit);
            options.FindProperty("bindSpriteTexture").boolValue = false;
            options.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    static void Stage(PaperSpriteBook book)
    {
        Edit(Theme + "/DaylightBookStage.prefab", root =>
        {
            int index = 0;
            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                string key = renderer.sprite != null ? renderer.sprite.name : "";
                var existing = renderer.GetComponent<PaperSpriteLoop>();
                if (existing != null) key = existing.strip;
                var strip = book.Find(key);
                if (strip == null) continue;
                if (renderer.TryGetComponent<PaperPlantWind>(out var wind)) wind.enabled = false;
                if (renderer.TryGetComponent<PaperFlame>(out var flame)) flame.enabled = false;
                var loop = existing == null ? renderer.gameObject.AddComponent<PaperSpriteLoop>() : existing;
                Attach(loop, renderer, book, strip);
                loop.offset = key == "SacredFire" ? 0 : Mathf.Repeat(.61f * index++, 3.75f);
                loop.speed = key == "SacredFire" ? 1 : .78f + (index % 7) * .065f;
            }
        });
    }

    static void Attach(PaperSpriteLoop loop, SpriteRenderer renderer, PaperSpriteBook book, PaperSpriteBook.Strip strip)
    {
        loop.artwork = renderer;
        loop.book = book;
        loop.strip = strip.key;
        renderer.sharedMaterial = paper;
        renderer.sprite = strip.frames[0].sprite;
    }

    static void Effects(PaperSpriteBook book)
    {
        foreach (var file in Directory.GetFiles(Theme + "/SkillCues", "*.prefab"))
        {
            string path = file.Replace('\\','/');
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab.GetComponentsInChildren<SpriteRenderer>(true).Any(renderer =>
                renderer.sprite != null && book.Find(renderer.sprite.name) != null)) continue;
            Edit(path, root =>
            {
                foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (renderer.sprite == null) continue;
                    var strip = book.Find(renderer.sprite.name);
                    if (strip == null) continue;
                    var impact = renderer.GetComponentInParent<ImpactSprite>();
                    if (impact != null)
                    {
                        impact.paintedBook = book;
                        impact.paintedStrip = strip.key;
                        renderer.sharedMaterial = paper;
                        renderer.sprite = strip.frames[0].sprite;
                    }
                    else
                    {
                        var loop = renderer.gameObject.AddComponent<PaperSpriteLoop>();
                        Attach(loop, renderer, book, strip);
                    }
                }
            });
        }
    }

    static void Edit(string path, Action<GameObject> change)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try { change(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void Bind(string asset, string windup, string release, string recovery)
    {
        var motion = AssetDatabase.LoadAssetAtPath<SkillPresentation>(Theme + "/" + asset + ".asset");
        motion.frameWindup = windup; motion.frameRelease = release; motion.frameRecovery = recovery;
        EditorUtility.SetDirty(motion);
    }
}
