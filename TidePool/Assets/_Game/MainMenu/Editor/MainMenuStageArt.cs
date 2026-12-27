using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

//主菜单的巨手布景、控制台和拉丝金属贴图
internal static class MainMenuStageArt
{
    private const string HandFinish = "Assets/_Game/GiantHand/GimbalFinish/";
    private const string Art = "Assets/_Game/MainMenu/Art/";
    private static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };

    //优先读取已有的按钮贴图，缺失时生成并保存
    internal static Sprite BrushedButton()
    {
        string path = Art + "Brushed Control.asset";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite) return sprite;
        var texture = new Texture2D(256, 64, TextureFormat.RGB24, false) { name = "Brushed steel", wrapMode = TextureWrapMode.Clamp };
        //用纵向明暗渐变和柏林噪声生成拉丝纹理
        for (int y = 0; y < texture.height; y++)
        {
            for (int x = 0; x < texture.width; x++)
            {
                float grain = Mathf.PerlinNoise(x * .047f, y * .81f) - .5f;
                float vertical = y / (texture.height - 1f);
                float inc = Mathf.Lerp(-.08f,.13f,vertical) + grain * .14f;
                texture.SetPixel(x, y, new Color(.25f+inc,.33f+inc,.36f+inc));
            }
        }
        texture.Apply();
        sprite = Sprite.Create(texture, new Rect(0,0,texture.width,texture.height), new Vector2(.5f,.5f));
        sprite.name = "Brushed control";
        AssetDatabase.CreateAsset(sprite, path);
        AssetDatabase.AddObjectToAsset(texture, path);
        return sprite;
    }

    //读取巨手网格，搭建主菜单布景
    internal static void Build()
    {
        var meshes = AssetDatabase.FindAssets("t:Mesh", new[] { HandFinish.TrimEnd('/') })
            .Select(guid => AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid)))
            .ToDictionary(mesh => mesh.name);
        var stage = new GameObject("GiantHand Console").transform;
        var frame = Finish("Console Frame", new Color32(98, 113, 121, 255), .66f, .55f);
        var face = Finish("Console Enamel", new Color32(32, 104, 118, 255), .17f, .31f);
        face.SetTexture("_BaseMap", BrushedButton().texture);
        EditorUtility.SetDirty(face);
        var arm = TintedSteel("Arm");
        var wrist = TintedSteel("Wrist");
        var steel = TintedSteel("Hand");
        //叠放金属外框和青色内板，组成控制台
        Plate(stage, frame, "Brushed steel frame", 4.28f, 4.58f, .27f, .19f, At(1230, 510, .1f));
        Plate(stage, face, "Deep teal inset", 4.01f, 4.31f, .10f, .15f, At(1230, 510, -.027f));

        //依次摆放墙座、机械臂连杆、腕部和掌架
        Place(stage, arm, meshes["GH_WallCollar"], At(775, 73, .46f), new Vector3(.46f,.82f,.82f), Quaternion.Euler(12, 70, 18));
        Span(stage, arm, meshes["GH_ArmLink_01"], At(782, 78, .40f), At(1015, 166, .36f), .44f);
        Place(stage, wrist, meshes["GH_Gimbal_08_Outer"], At(1008, 167, .33f), new Vector3(.64f,.64f,.32f), Quaternion.Euler(0, 0, 30));
        Span(stage, arm, meshes["GH_ArmLink_02"], At(1015, 167, .34f), At(1130, 239, .27f), .51f);
        Place(stage, steel, meshes["GH_PalmFrame"], At(1204, 235, .18f), new Vector3(2.24f,.96f,.44f),
            Quaternion.Euler(14, 0, 11));

        //用与输入框一致的画布坐标布置五指，负 Z 让末端指节位于钢框前
        // Pixel coordinates share the 1600×900 frame with the actual input fields.
        // Negative Z brings the last links in front of the steel rim.
        var points = new[]
        {
            new[] { At(1127,235,.10f), At(1045,268,.15f), At(1003,366,-.12f), At(1030,439,-.27f) },
            new[] { At(1197,219,.05f), At(1237,206,.04f), At(1266,278,-.19f), At(1246,323,-.26f) },
            new[] { At(1252,222,.06f), At(1302,217,.09f), At(1330,290,-.20f), At(1318,338,-.27f) },
            new[] { At(1301,238,.13f), At(1380,246,.10f), At(1438,308,-.15f), At(1441,376,-.26f) },
            new[] { At(1336,259,.19f), At(1460,299,.09f), At(1470,401,-.17f), At(1432,489,-.27f) }
        };
        //按四个定位点拼接每根手指的三段指节
        for (int finger = 0; finger < Fingers.Length; finger++)
        {
            for (int link = 0; link < 3; link++)
            {
                string key = "GH_" + Fingers[finger] + "_Link" + (link + 1);
                Span(stage, steel, meshes[key], points[finger][link], points[finger][link + 1], .48f - link * .045f);
            }
        }

        //添加冷色主光和金属轮廓光
        AddLight(stage, "Cool key", new Color(.76f,.90f,1f), 1.35f, new Vector3(23,-30,19));
        AddLight(stage, "Steel edge", new Color(.43f,.72f,1f), .52f, new Vector3(53,44,2));
    }

    //将画布像素坐标转换成以画面中心为原点的布景坐标
    private static Vector3 At(float x, float y, float z) => new Vector3((x - 800f) / 100f, (450f - y) / 100f, z);

    //将网格的最长轴对准两点方向，按两点距离调整长度
    private static void Span(Transform stage, Material material, Mesh mesh, Vector3 start, Vector3 end, float width)
    {
        Vector3 vector = end - start;
        Vector3 direction = vector.normalized;
        Vector3 up = Vector3.Cross(Vector3.forward, direction).normalized;
        Quaternion pose = Quaternion.LookRotation(Vector3.Cross(direction, up), up);
        var size = mesh.bounds.size;
        bool xLong = size.x >= size.y && size.x >= size.z;
        bool yLong = !xLong && size.y >= size.z;
        Vector3 axis = xLong ? Vector3.right : yLong ? Vector3.up : Vector3.forward;
        var dimensions = new Vector3(width, width, width);
        dimensions[xLong ? 0 : yLong ? 1 : 2] = vector.magnitude + width * .23f;
        Place(stage, material, mesh, (start + end) * .5f, dimensions, pose * Quaternion.FromToRotation(axis, Vector3.right));
    }

    //按目标尺寸缩放网格，补偿网格中心偏移后摆放到位
    private static void Place(Transform stage, Material material, Mesh mesh, Vector3 center, Vector3 dimensions, Quaternion pose)
    {
        var piece = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        piece.transform.SetParent(stage, false);
        var bounds = mesh.bounds;
        var scale = new Vector3(dimensions.x / bounds.size.x, dimensions.y / bounds.size.y, dimensions.z / bounds.size.z);
        piece.transform.localScale = scale;
        piece.transform.SetPositionAndRotation(center - pose * Vector3.Scale(bounds.center, scale), pose);
        piece.GetComponent<MeshFilter>().sharedMesh = mesh;
        piece.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    //生成带圆角和倒角的控制台板件
    private static void Plate(Transform stage, Material material, string name, float w, float h, float depth, float radius, Vector3 center)
    {
        string path = Art + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh)
        {
            mesh = new Mesh { name = name };
            AssetDatabase.CreateAsset(mesh, path);
        }
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        const int steps = 8;
        const int count = steps * 4;
        float bevel = .048f;
        //沿厚度方向生成三圈圆角轮廓
        for (int ring = 0; ring < 3; ring++)
        {
            float inset = ring == 0 ? bevel : 0;
            float z = ring == 0 ? -depth * .5f : ring == 1 ? -depth * .5f + bevel : depth * .5f;
            for (int corner = 0; corner < 4; corner++)
            {
                float x = (corner == 0 || corner == 3 ? 1 : -1) * (w * .5f - radius);
                float y = (corner < 2 ? 1 : -1) * (h * .5f - radius);
                for (int step = 0; step < steps; step++)
                {
                    float angle = (corner + step / (steps - 1f)) * Mathf.PI * .5f;
                    vertices.Add(new Vector3(x + Mathf.Cos(angle) * (radius - inset), y + Mathf.Sin(angle) * (radius - inset), z));
                }
            }
        }
        //用三角形拼出正面，再连接相邻轮廓形成倒角和侧面
        for (int i = 1; i < count - 1; i++) triangles.AddRange(new[] { 0, i + 1, i });
        for (int ring = 0; ring < 2; ring++)
        {
            for (int i = 0; i < count; i++)
            {
                int a = ring * count + i;
                int b = ring * count + (i + 1) % count;
                triangles.AddRange(new[] { a, b, a + count, b, b + count, a + count });
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.SetUVs(0, vertices.Select(vertex => new Vector2(vertex.x / w + .5f, vertex.y / h + .5f)).ToList());
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var piece = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        piece.transform.SetParent(stage, false);
        piece.transform.position = center;
        piece.GetComponent<MeshFilter>().sharedMesh = mesh;
        piece.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    //创建或更新面板材质，设置底色、金属度和光滑度
    private static Material Finish(string name, Color color, float metal, float smoothness)
    {
        string path = Art + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metal);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    //复用原巨手材质的属性，给菜单模型设置统一的钢材色调
    private static Material TintedSteel(string part)
    {
        string path = Art + "Menu Steel " + part + ".mat";
        var source = AssetDatabase.LoadAssetAtPath<Material>(HandFinish + "Steel_" + part + ".mat");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(source);
            AssetDatabase.CreateAsset(material, path);
        }
        material.CopyPropertiesFromMaterial(source);
        material.SetColor("_BaseColor", new Color32(126, 158, 171, 255));
        material.SetFloat("_Smoothness", .66f);
        EditorUtility.SetDirty(material);
        return material;
    }

    //创建方向光并设置角度、颜色和强度
    private static void AddLight(Transform stage, string name, Color color, float intensity, Vector3 rotation)
    {
        var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
        light.transform.SetParent(stage, false);
        light.transform.rotation = Quaternion.Euler(rotation);
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
    }
}