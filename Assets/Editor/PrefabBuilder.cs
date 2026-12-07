using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TopDown.View;

namespace TopDown.EditorTools
{
    /// <summary>生成 UI 与战斗 Prefab（UI 从现有场景提取一次，战斗 Prefab 程序化创建）。</summary>
    public static class PrefabBuilder
    {
        private const string UiDir = "Assets/Resources/Prefabs/UI";
        private const string BattleDir = "Assets/Resources/Prefabs/Battle";
        private const string MaterialDir = "Assets/Resources/Materials";

        [MenuItem("Tools/TopDown/Build Prefabs")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Build Prefabs", "请先退出 Play 模式。", "好");
                return;
            }

            EnsureFolders();
            ExtractUiPrefabs();
            BuildBattlePrefabs();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene("Assets/Data/Scenes/Enter.unity");
            Debug.Log("[PrefabBuilder] prefabs generated");
        }

        private static void EnsureFolders()
        {
            CreateFolder("Assets/Resources");
            CreateFolder("Assets/Resources/Prefabs");
            CreateFolder(UiDir);
            CreateFolder(BattleDir);
            CreateFolder(MaterialDir);
        }

        private static void CreateFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) AssetDatabase.CreateFolder(parent, name);
        }

        private static void ExtractUiPrefabs()
        {
            ExtractFromScene("Assets/Data/Scenes/Enter.unity", "LoadingCanvas", UiDir + "/LoadingCanvas.prefab");
            ExtractFromScene("Assets/Data/Scenes/Login.unity", "LoginCanvas", UiDir + "/LoginCanvas.prefab");
            ExtractFromScene("Assets/Data/Scenes/MainMenu.unity", "MainMenuCanvas", UiDir + "/MainMenuCanvas.prefab");
            ExtractFromScene("Assets/Data/Scenes/MainMenu.unity", "RoomCanvas", UiDir + "/RoomCanvas.prefab");
            ExtractFromScene("Assets/Data/Scenes/Town.unity", "TownCanvas", UiDir + "/TownCanvas.prefab");
            ExtractFromScene("Assets/Data/Scenes/Battle.unity", "BattleHudCanvas", UiDir + "/BattleHudCanvas.prefab");
            ExtractFromScene("Assets/Data/Scenes/Battle.unity", "BattleExitCanvas", UiDir + "/BattleExitCanvas.prefab");
        }

        private static void ExtractFromScene(string scenePath, string objectName, string prefabPath)
        {
            if (!File.Exists(scenePath)) return;

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameObject target = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == objectName) { target = root; break; }
            }

            if (target == null)
            {
                Debug.LogWarning("[PrefabBuilder] " + objectName + " not found in " + scenePath);
                return;
            }

            PrefabUtility.SaveAsPrefabAsset(target, prefabPath);
            Debug.Log("[PrefabBuilder] saved " + prefabPath);
        }

        private static void BuildBattlePrefabs()
        {
            DestroyOld(BattleDir + "/Protagonist.prefab");
            DestroyOld(BattleDir + "/Cannon.prefab");
            DestroyOld(BattleDir + "/Monster.prefab");
            DestroyOld(BattleDir + "/MonsterBullet.prefab");

            // Protagonist
            GameObject hero = new GameObject("Protagonist");
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(hero.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            body.transform.localScale = new Vector3(0.7f, 0.95f, 0.7f);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = CreateMaterial("Protagonist.mat", new Color(0.25f, 0.55f, 1f));

            GameObject gun = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gun.name = "Gun";
            gun.transform.SetParent(hero.transform, false);
            gun.transform.localPosition = new Vector3(0.35f, 1.25f, 0.45f);
            gun.transform.localScale = new Vector3(0.15f, 0.15f, 0.8f);
            Object.DestroyImmediate(gun.GetComponent<Collider>());
            gun.GetComponent<Renderer>().sharedMaterial = CreateMaterial("Cannon.mat", new Color(0.9f, 0.75f, 0.25f));
            PrefabUtility.SaveAsPrefabAsset(hero, BattleDir + "/Protagonist.prefab");
            Object.DestroyImmediate(hero);

            // Cannon
            GameObject cannon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cannon.name = "Cannon";
            cannon.transform.localScale = Vector3.one * 0.34f;
            Object.DestroyImmediate(cannon.GetComponent<Collider>());
            cannon.GetComponent<Renderer>().sharedMaterial = CreateMaterial("Cannon.mat", new Color(1f, 0.9f, 0.35f));
            PrefabUtility.SaveAsPrefabAsset(cannon, BattleDir + "/Cannon.prefab");
            Object.DestroyImmediate(cannon);

            // Monster
            GameObject monster = GameObject.CreatePrimitive(PrimitiveType.Cube);
            monster.name = "Monster";
            monster.transform.localScale = new Vector3(0.85f, 0.85f, 0.85f);
            monster.transform.position = new Vector3(0f, 0.45f, 0f);
            Object.DestroyImmediate(monster.GetComponent<Collider>());
            monster.GetComponent<Renderer>().sharedMaterial = CreateMaterial("Monster.mat", new Color(0.85f, 0.25f, 0.22f));
            PrefabUtility.SaveAsPrefabAsset(monster, BattleDir + "/Monster.prefab");
            Object.DestroyImmediate(monster);

            // Monster bullet
            GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bullet.name = "MonsterBullet";
            bullet.transform.localScale = Vector3.one * 0.22f;
            Object.DestroyImmediate(bullet.GetComponent<Collider>());
            bullet.GetComponent<Renderer>().sharedMaterial = CreateMaterial("Bullet.mat", new Color(1f, 0.35f, 0.2f));
            bullet.AddComponent<MonsterBulletView>();
            PrefabUtility.SaveAsPrefabAsset(bullet, BattleDir + "/MonsterBullet.prefab");
            Object.DestroyImmediate(bullet);
        }

        private static Material CreateMaterial(string fileName, Color color)
        {
            string path = MaterialDir + "/" + fileName;
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard")) { color = color };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.color = color;
                EditorUtility.SetDirty(material);
            }

            return material;
        }

        private static void DestroyOld(string path)
        {
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        }
    }
}
