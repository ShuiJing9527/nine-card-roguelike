// Run in the isolated authoring project after cut_orderlands_master_rig.py.
using System;
using System.Collections.Generic;
using System.IO;
using Qiling;
using UnityEditor;
using UnityEngine;

public static class AuthorOrderlandsMasterRig
{
    const string Theme = "Assets/Presentation/OrderlandsDaylight";
    const string Assets = Theme + "/MasterRig";
    static readonly Vector2 Feet = new Vector2(529, 1087);
    static readonly Vector2 Hips = new Vector2(526, 928);
    const float PixelsPerUnit = 350;
    [Serializable] sealed class Manifest { public Part[] parts; }
    [Serializable] sealed class Part { public string name; public float x, y, ppu, pivotX, pivotY; }
    static Dictionary<string, Part> parts;
    static Material paper;

    public static void Run()
    {
        var input = JsonUtility.FromJson<Manifest>(File.ReadAllText(Assets + "/rig.json"));
        parts = new Dictionary<string, Part>();
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var part in input.parts)
            {
                parts.Add(part.name, part);
                var importer = (TextureImporter)AssetImporter.GetAtPath(Assets + "/" + part.name + ".png");
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2(part.pivotX, part.pivotY);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = part.ppu;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }

        paper = AssetDatabase.LoadAssetAtPath<Material>(Theme + "/SpriteCels/Cel Paper.mat");
        if (paper == null) throw new InvalidDataException("Shared paper material missing");
        string file = Theme + "/HunterSpirit.prefab";
        var root = PrefabUtility.LoadPrefabContents(file);
        try
        {
            var unit = root.GetComponent<UnitPresentation>();
            foreach (var renderer in unit.visualRoot.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer != unit.contactShadow) renderer.enabled = false;
            if (unit.painted != null) unit.painted.enabled = false;
            if (unit.paperBow != null) unit.paperBow.enabled = false;
            unit.painted = null;
            unit.paperBow = null;
            var existing = unit.visualRoot.Find("Master character skeleton");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

            var skeleton = Node(unit.visualRoot,"Master character skeleton",unit.groundAnchor.localPosition);
            var rig = skeleton.gameObject.AddComponent<MasterBowRig>();
            Draw(skeleton,"FarLeg",Feet,-2);
            Draw(skeleton,"NearLeg",Feet,-1);
            rig.body = Node(skeleton,"Torso bone",Delta(Hips,Feet));
            var torso = Draw(rig.body,"Torso",Hips,0);
            var head = Draw(rig.body,"Head",Hips,4);
            Draw(rig.body,"Scarf",Hips,5);
            rig.grip = Arm(rig.body,"Grip",new Vector2(822,752),1,2);
            rig.draw = Arm(rig.body,"String",new Vector2(480,775),6,7);
            rig.stringHand = Draw(rig.body,"StringHand",Hips,11).transform;
            rig.pinch = Node(rig.stringHand,"Pinch / string midpoint",Delta(new Vector2(517,777),new Vector2(480,775)));
            var gripCenter = new Vector2(873,745);
            rig.bow = Node(rig.body,"Fixed grip and bow",Delta(gripCenter,Hips));
            Draw(rig.bow,"PalmBehind",gripCenter,8);
            Draw(rig.bow,"WingBow",gripCenter,9);
            Draw(rig.bow,"FingersFront",gripCenter,12);
            rig.bowWrist = Node(rig.bow,"Wrist socket",Delta(new Vector2(822,752),gripCenter));
            rig.upperTip = Node(rig.bow,"Upper string peg",Delta(new Vector2(754,467),gripCenter));
            rig.lowerTip = Node(rig.bow,"Lower string peg",Delta(new Vector2(737,970),gripCenter));
            rig.upperString = String(rig.body,"Upper string",3);
            rig.lowerString = String(rig.body,"Lower string",10);
            var shaft = Node(rig.body,"Nocked arrow",Vector3.zero).gameObject.AddComponent<SpriteRenderer>();
            shaft.sharedMaterial = paper;
            shaft.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Theme + "/RigPolish/Arrow.png");
            shaft.sortingOrder = 10;
            shaft.transform.localScale = Vector3.one * .78f;
            shaft.enabled = false;
            rig.nockedArrow = shaft;
            rig.masterKnot = Delta(new Vector2(663,771),Hips);
            rig.idleBow = Delta(new Vector2(867,775),Hips);
            rig.idleHand = Delta(new Vector2(414,875),Hips);
            rig.drawHand = Delta(new Vector2(510,746),Hips);
            rig.idleBowAngle = -7f;
            rig.drawBowAngle = 0;
            rig.arrowLength = 1.49f;
            rig.stringWidth = .023f;
            unit.masterRig = rig;
            unit.spriteRenderer = torso;
            unit.sprite = torso.sprite;
            unit.headRenderer = head;
            rig.Master();
            PrefabUtility.SaveAsPrefabAsset(root,file);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("ORDERLANDS_MASTER_RIG_BOUND");
    }

    static MasterBowRig.Arm Arm(Transform body,string name,Vector2 wrist,int back,int front)
    {
        var first = parts[name+"Upper"];
        var second = parts[name+"Forearm"];
        var near = Draw(body,name+"Upper",Hips,back).transform;
        var far = Draw(near,name+"Forearm",new Vector2(first.x,first.y),front).transform;
        var end = Node(far,"Rigid wrist",Delta(wrist,new Vector2(second.x,second.y)));
        return new MasterBowRig.Arm {upper=near,fore=far,wrist=end,bend=-1};
    }

    static Transform String(Transform body,string label,int order)
    {
        var transform = Node(body,label,Vector3.zero);
        var renderer = transform.gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Assets+"/String.png");
        renderer.sharedMaterial = paper;
        renderer.sortingOrder = order;
        return transform;
    }

    static SpriteRenderer Draw(Transform parent,string name,Vector2 origin,int layer)
    {
        var part = parts[name];
        var renderer = Node(parent,name,Delta(new Vector2(part.x,part.y),origin)).gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Assets+"/"+name+".png");
        if (renderer.sprite == null) throw new InvalidDataException("Missing rig sprite "+name);
        renderer.sharedMaterial = paper;
        renderer.sortingOrder = layer;
        return renderer;
    }

    static Transform Node(Transform parent,string name,Vector3 position)
    {
        var node = new GameObject(name).transform;
        node.SetParent(parent,false);
        node.localPosition = position;
        return node;
    }

    static Vector2 Delta(Vector2 point,Vector2 root) => new Vector2(point.x-root.x,root.y-point.y)/PixelsPerUnit;
}
