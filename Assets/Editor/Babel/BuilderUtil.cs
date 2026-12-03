using System.IO;
using Babel.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Babel.EditorTools
{
    /// <summary>ビルダー共通の小道具。</summary>
    static class BuilderUtil
    {
        public const string Root = "Assets";
        public const string MaterialsDir = Root + "/Materials";
        public const string PiecesDir = Root + "/Prefabs/Pieces";
        public const string DataDir = Root + "/Data";
        public const string ItemsDir = DataDir + "/Items";
        public const string AnimationDir = Root + "/Animation";
        public const string PrefabsDir = Root + "/Prefabs";
        public const string TestScenesDir = "Assets/Scenes/Tests";

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>既存アセットがあればそれを返し（GUID を保つ）、無ければ作る。</summary>
        public static T LoadOrCreate<T>(string path) where T : ScriptableObject => LoadOrCreate<T>(path, out _);

        /// <summary>
        /// created が true のときだけ初期値を書き込むこと。インスペクターで調整した値を
        /// ビルダーの再実行で上書きしないため。
        /// </summary>
        public static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (asset != null) return asset;
            EnsureFolder(Path.GetDirectoryName(path));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        public static Material Material(string name, Color color, bool transparent = false, float smoothness = 0.2f)
        {
            EnsureFolder(MaterialsDir);
            var path = $"{MaterialsDir}/{name}.mat";
            var shader = Shader.Find(transparent ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (transparent) VisualSettings.MakeTransparent(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Cylinder(Transform parent, string name, Vector3 center, float diameter, float height, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Empty(Transform parent, string name, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go;
        }

        public static void SetPrivate(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogError($"[Builder] field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>リフレクションで値を入れる（SerializedObject で扱いにくい [Serializable] クラスのフィールド用）。</summary>
        public static void SetFieldValue(Object target, string field, object value)
        {
            var f = target.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f == null)
            {
                Debug.LogError($"[Builder] field '{field}' not found on {target.GetType().Name}");
                return;
            }
            f.SetValue(target, value);
            EditorUtility.SetDirty(target);
        }

        public static void SetPrivate(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogError($"[Builder] field '{field}' not found on {target.GetType().Name}");
                return;
            }
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
