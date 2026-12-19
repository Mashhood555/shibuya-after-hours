using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only bake of the imported first-person assets into Resources:
/// posed hand meshes (the source model is two open, unrigged hands), their URP Lit material,
/// and the Desert Eagle prefab with its materials. Re-run from the menu after changing a source file.
/// </summary>
public static class ImportedViewmodelBuilder
{
    const string HandModel = "Assets/Art/Hands/source/hand final.fbx";
    const string HandTextures = "Assets/Art/Hands/textures/";
    const string DeagleModel = "Assets/Art/Weapons/desert-eagle/source/Deagle_full.fbx";
    const string DeagleTextures = "Assets/Art/Weapons/desert-eagle/textures/";
    const string HandsOut = "Assets/Resources/Hands";
    const string MaterialsOut = "Assets/Art/Materials";

    // Model-space point of the Desert Eagle's grip and bore, measured from the FBX.
    static readonly Vector3 DeagleGrip = new Vector3(0f, 0.17f, -0.108f);
    static readonly Vector3 DeagleBore = new Vector3(0f, 0.241f, 0.108f);

    [MenuItem("Tools/Shibuya/Build Imported Viewmodels")]
    public static string Build()
    {
        Folder(HandsOut);
        Folder(MaterialsOut);
        string hands = BuildHands();
        string pistol = BuildPistol();
        AssetDatabase.SaveAssets();
        return hands + "; " + pistol;
    }

    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        Folder(Path.GetDirectoryName(path));
        AssetDatabase.CreateFolder(Path.GetDirectoryName(path), Path.GetFileName(path));
    }

    static Texture2D Import(string path, bool normal, bool linear = false, bool readable = false)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) return null;
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !normal && !linear;
        importer.maxTextureSize = 2048;
        importer.isReadable = readable;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material LitAsset(string path, Texture2D albedo, Texture2D normal)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", albedo);
        mat.SetColor("_BaseColor", Color.white);
        if (normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // A little self-light, so viewmodels stay readable in the unlit corners of the gallery.
    static void Lift(Material mat, Texture2D albedo, float amount)
    {
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        mat.SetTexture("_EmissionMap", albedo);
        mat.SetColor("_EmissionColor", Color.white * amount);
    }

    // ---------------------------------------------------------------- hands

    /// <summary>Joint chain for one baked pose. Angles are degrees of curl toward the palm.</summary>
    struct Pose
    {
        public float knuckle, middle, tip, thumbBase, thumbTip, wrist;
    }

    static readonly Pose Grip = new Pose { knuckle = 48f, middle = 80f, tip = 55f, thumbBase = 1f, thumbTip = 1f };
    // Same fist with the wrist cocked, so a blade can point forward while the forearm comes from below.
    const float HammerWrist = 35f;
    static readonly Pose Hammer = new Pose { knuckle = 48f, middle = 80f, tip = 55f, thumbBase = 1f, thumbTip = 1f, wrist = HammerWrist };
    static readonly Pose Open = new Pose { knuckle = 14f, middle = 22f, tip = 14f, thumbBase = 0.15f, thumbTip = 0.15f };

    // Source space: fingers +Y, palm +X, thumbs toward the middle. Right hand sits at -Z.
    static string BuildHands()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(HandModel);
        if (model == null) return "hand model missing";
        var albedo = Import(HandTextures + "texture_basecolor.png", false);
        var normal = Import(HandTextures + "canvas.png", true); // "canvas" is the tangent-space normal map
        var mat = LitAsset(HandsOut + "/FPHands.mat", albedo, normal);
        mat.SetFloat("_Smoothness", 0.15f);
        mat.SetColor("_BaseColor", new Color(0.72f, 0.72f, 0.74f)); // the warm track lights overexpose full white
        Lift(mat, albedo, 0.012f);

        var instance = Object.Instantiate(model);
        instance.transform.position = Vector3.zero;
        var filter = instance.GetComponentInChildren<MeshFilter>();
        Mesh source = filter.sharedMesh;
        Matrix4x4 m = filter.transform.localToWorldMatrix;
        Matrix4x4 normalMatrix = m.inverse.transpose;

        var vertices = source.vertices;
        var normals = source.normals;
        var tangents = source.tangents;
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = m.MultiplyPoint3x4(vertices[i]);
            normals[i] = normalMatrix.MultiplyVector(normals[i]).normalized;
            Vector3 t = m.MultiplyVector(tangents[i]).normalized;
            tangents[i] = new Vector4(t.x, t.y, t.z, tangents[i].w);
        }
        Object.DestroyImmediate(instance);

        Bake("RightHammer", 1f, Hammer, source, vertices, normals, tangents);
        Bake("RightGrip", 1f, Grip, source, vertices, normals, tangents);
        Bake("LeftGrip", -1f, Grip, source, vertices, normals, tangents);
        Bake("LeftOpen", -1f, Open, source, vertices, normals, tangents);
        return "hands baked";
    }

    static float Smooth(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

    /// <summary>Cuts one hand out of the pair, curls it and re-centres it on the grip point.</summary>
    static void Bake(string name, float side, Pose pose, Mesh source, Vector3[] vertices, Vector3[] normals, Vector4[] tangents)
    {
        // The two hands are separate islands on either side of z = 0; right is -Z.
        var remap = new Dictionary<int, int>();
        var picked = new List<int>();
        var triangles = new List<int>();
        var all = source.triangles;
        for (int t = 0; t < all.Length; t += 3)
        {
            if (vertices[all[t]].z * side > 0f) continue;
            for (int k = 0; k < 3; k++)
            {
                int old = all[t + k];
                if (!remap.TryGetValue(old, out int fresh)) { remap[old] = fresh = picked.Count; picked.Add(old); }
                triangles.Add(fresh);
            }
        }

        float sum = 0f;
        int count = 0;
        foreach (int i in picked)
            if (vertices[i].y > 0.38f) { sum += vertices[i].z; count++; }
        float centre = sum / Mathf.Max(1, count);
        Vector3 grip = new Vector3(0.068f, 0.232f, centre);

        // Thumb: two joints, aimed across the front of the handle.
        Vector3 thumb1 = new Vector3(0.015f, 0.14f, centre + side * 0.075f);
        Vector3 thumb2 = new Vector3(0.07f, 0.215f, centre + side * 0.135f);
        Vector3 rest1 = new Vector3(0.055f, 0.075f, side * 0.06f).normalized;
        Vector3 rest2 = new Vector3(0.06f, 0.065f, side * 0.065f).normalized;
        Quaternion bend1 = Quaternion.Slerp(Quaternion.identity,
            Quaternion.FromToRotation(rest1, new Vector3(0.8f, 0.55f, side * 0.15f).normalized), pose.thumbBase);
        Vector3 aimed = Quaternion.Inverse(bend1) * new Vector3(0.45f, 0.5f, -side * 0.7f).normalized;
        Quaternion bend2 = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(rest2, aimed), pose.thumbTip);

        var outVertices = new Vector3[picked.Count];
        var outNormals = new Vector3[picked.Count];
        var outTangents = new Vector4[picked.Count];
        var outUv = new Vector2[picked.Count];
        var uv = source.uv;
        for (int n = 0; n < picked.Count; n++)
        {
            int i = picked[n];
            Vector3 rest = vertices[i], p = rest, nrm = normals[i], tan = tangents[i];
            float inward = side * (rest.z - centre);
            float thumbness = Smooth(0.075f, 0.12f, inward) * Smooth(0.09f, 0.16f, rest.y) * (1f - Smooth(0.31f, 0.35f, rest.y));

            void Turn(Vector3 pivot, Quaternion rotation, float weight)
            {
                if (weight <= 0f) return;
                Quaternion r = Quaternion.Slerp(Quaternion.identity, rotation, weight);
                p = pivot + r * (p - pivot);
                nrm = r * nrm;
                tan = r * tan;
            }

            // Forward kinematics on rest positions: farthest joint first.
            float finger = 1f - thumbness;
            Turn(new Vector3(-0.012f, 0.42f, centre), Quaternion.Euler(0f, 0f, -pose.tip), finger * Smooth(0.4f, 0.44f, rest.y));
            Turn(new Vector3(-0.012f, 0.345f, centre), Quaternion.Euler(0f, 0f, -pose.middle), finger * Smooth(0.32f, 0.37f, rest.y));
            Turn(new Vector3(-0.008f, 0.258f, centre), Quaternion.Euler(0f, 0f, -pose.knuckle), finger * Smooth(0.225f, 0.29f, rest.y));
            Turn(thumb2, bend2, thumbness * Smooth(0.19f, 0.24f, rest.y));
            Turn(thumb1, bend1, thumbness);

            // Lengthen the sleeve so its open end always stays below the frame.
            if (rest.y < -0.2f) p.y += (rest.y + 0.2f) * 2f;
            Turn(new Vector3(0f, 0.07f, centre), Quaternion.Euler(side * pose.wrist, 0f, 0f), 1f - Smooth(0f, 0.14f, rest.y));

            outVertices[n] = p - grip;
            outNormals[n] = nrm.normalized;
            outTangents[n] = new Vector4(tan.x, tan.y, tan.z, tangents[i].w);
            outUv[n] = uv[i];
        }

        CapSleeve(ref outVertices, ref outNormals, ref outTangents, ref outUv, triangles);

        string path = $"{HandsOut}/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool created = mesh == null;
        if (created) mesh = new Mesh();
        mesh.Clear();
        mesh.name = name;
        mesh.vertices = outVertices;
        mesh.normals = outNormals;
        mesh.tangents = outTangents;
        mesh.uv = outUv;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();
        if (created) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
    }

    /// <summary>Closes the open elbow end, so a swinging arm never shows a hollow sleeve.</summary>
    static void CapSleeve(ref Vector3[] vertices, ref Vector3[] normals, ref Vector4[] tangents, ref Vector2[] uv, List<int> triangles)
    {
        // Weld by position (UV seams split vertices), then keep the edges only one triangle uses.
        var weld = new Dictionary<Vector3, int>();
        var id = new int[vertices.Length];
        float lowest = float.MaxValue;
        for (int i = 0; i < vertices.Length; i++)
        {
            if (!weld.TryGetValue(vertices[i], out id[i])) weld[vertices[i]] = id[i] = i;
            lowest = Mathf.Min(lowest, vertices[i].y);
        }
        var edges = new Dictionary<(int, int), int>();
        for (int t = 0; t < triangles.Count; t += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = id[triangles[t + k]], b = id[triangles[t + (k + 1) % 3]];
                if (edges.ContainsKey((b, a))) edges.Remove((b, a));
                else edges[(a, b)] = 1;
            }

        var rim = new List<(int a, int b)>();
        Vector3 centre = Vector3.zero;
        foreach (var edge in edges.Keys)
        {
            if (vertices[edge.Item1].y > lowest + 0.25f) continue; // the sleeve's end, not the glove's openings
            rim.Add(edge);
            centre += vertices[edge.Item1];
        }
        if (rim.Count == 0) return;
        centre /= rim.Count;

        var v = new List<Vector3>(vertices);
        var n = new List<Vector3>(normals);
        var tan = new List<Vector4>(tangents);
        var u = new List<Vector2>(uv);
        Vector3 facing = Vector3.down;
        int Add(Vector3 position, Vector2 coordinate)
        {
            v.Add(position);
            n.Add(facing);
            tan.Add(new Vector4(1f, 0f, 0f, 1f));
            u.Add(coordinate);
            return v.Count - 1;
        }
        Vector2 cloth = uv[rim[0].a];
        int hub = Add(centre, cloth);
        foreach (var (a, b) in rim)
        {
            triangles.Add(Add(vertices[b], cloth));
            triangles.Add(Add(vertices[a], cloth));
            triangles.Add(hub);
        }
        vertices = v.ToArray();
        normals = n.ToArray();
        tangents = tan.ToArray();
        uv = u.ToArray();
    }

    // ---------------------------------------------------------------- Desert Eagle

    static string BuildPistol()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(DeagleModel);
        if (model == null) return "no Desert Eagle model, keeping the primitive pistol";

        var materials = new Dictionary<string, Material>();
        foreach (string part in new[] { "MainBody", "Slide", "Magazine", "Bullet" })
        {
            string prefix = DeagleTextures + "T_Deagle_" + part + "_";
            var albedo = Import(prefix + "BaseColor.png", false);
            var normal = Import(prefix + "Normal.png", true);
            var mat = LitAsset($"{MaterialsOut}/Deagle_{part}.mat", albedo, normal);
            var packed = PackMetallicSmoothness(prefix);
            if (packed != null)
            {
                mat.SetTexture("_MetallicGlossMap", packed);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Smoothness", 1f);
            }
            Lift(mat, albedo, 0.05f);
            materials[part] = mat;
        }

        var root = new GameObject("DesertEagle");
        var mesh = (GameObject)Object.Instantiate(model, root.transform);
        mesh.name = "Model";
        mesh.transform.localPosition = -DeagleGrip;
        foreach (var r in mesh.GetComponentsInChildren<MeshRenderer>(true))
        {
            var shared = r.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
                if (shared[i] != null && materials.TryGetValue(shared[i].name, out Material mat)) shared[i] = mat;
            r.sharedMaterials = shared;
        }
        var muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(root.transform, false);
        muzzle.localPosition = DeagleBore - DeagleGrip;

        PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Weapons/DesertEagle.prefab");
        Object.DestroyImmediate(root);
        return "Desert Eagle prefab built";
    }

    /// <summary>URP Lit wants metallic in R and smoothness in A; the source ships metallic and roughness apart.</summary>
    static Texture2D PackMetallicSmoothness(string prefix)
    {
        var metallic = Import(prefix + "Metallic.png", false, true, true);
        var roughness = Import(prefix + "Roughness.png", false, true, true);
        if (metallic == null || roughness == null) return null;

        int w = metallic.width, h = metallic.height;
        var output = new Color32[w * h];
        var m = metallic.GetPixels32();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte smooth = (byte)(255f * (1f - roughness.GetPixelBilinear((x + 0.5f) / w, (y + 0.5f) / h).r));
                byte metal = m[y * w + x].r;
                output[y * w + x] = new Color32(metal, metal, metal, smooth);
            }

        var packed = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        packed.SetPixels32(output);
        string path = prefix + "MetallicSmoothness.png";
        File.WriteAllBytes(path, packed.EncodeToPNG());
        Object.DestroyImmediate(packed);
        AssetDatabase.ImportAsset(path);
        Import(prefix + "Metallic.png", false, true);
        Import(prefix + "Roughness.png", false, true);
        return Import(path, false, true);
    }
}
