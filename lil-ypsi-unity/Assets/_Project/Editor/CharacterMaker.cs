using LilYpsi.Jobs;
using LilYpsi.People;
using LilYpsi.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Make The Characters. Gives the player, the driver in the car and the Yber passenger the body that
    /// BodyBuilder models. Running it again is fine.
    /// </summary>
    public static class CharacterMaker
    {
        const string PersonPath = "Assets/_Project/Prefabs/Person.prefab", MaterialPath = "Assets/_Project/Materials/People.mat";

        public static Material Skin
        {
            get
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
                if (material == null)
                {
                    material = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Materials/City.shader")) { name = "People" };
                    AssetDatabase.CreateAsset(material, MaterialPath);
                }
                material.EnableKeyword("_PEOPLE");
                material.SetFloat("_People", 1f);
                EditorUtility.SetDirty(material);
                return material;
            }
        }

        [MenuItem("Lil Ypsi/Make The Characters")]
        public static void Make()
        {
            GameObject person = PrefabUtility.LoadPrefabContents(PersonPath);
            if (person.transform.Find("Body") is Transform old) Object.DestroyImmediate(old.gameObject);
            NewBody(person.transform, "Body", true, person.GetComponent<WalkingPerson>());
            PrefabUtility.SaveAsPrefabAsset(person, PersonPath);
            PrefabUtility.UnloadPrefabContents(person);

            foreach (string scene in new[] { "TestDrive", "YpsiStreets" })
            {
                EditorSceneManager.OpenScene($"Assets/_Project/Scenes/{scene}.unity");
                foreach (Passenger passenger in Object.FindObjectsByType<Passenger>(FindObjectsInactive.Include)) DressPassenger(passenger);
                var player = Object.FindAnyObjectByType<GetInAndOut>(FindObjectsInactive.Include);
                if (player == null) continue; // the empty test track
                var fields = new SerializedObject(player);
                Transform car = ((Component)fields.FindProperty("car").objectReferenceValue).transform;
                if (car.Find("Driver") is Transform before) Object.DestroyImmediate(before.gameObject);
                PersonBody driver = NewBody(car, "Driver", true, null);
                driver.transform.localPosition = PersonBody.Seat;
                driver.Seated = true;
                fields.FindProperty("driver").objectReferenceValue = driver.gameObject;
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveOpenScenes();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Characters] The player, the driver and the passenger have their bodies.");
        }

        public static void DressPassenger(Passenger passenger)
        {
            Transform all = passenger.transform;
            while (all.childCount > 0) Object.DestroyImmediate(all.GetChild(0).gameObject);
            PersonBody body = NewBody(all, "Body", false, null);
            var fields = new SerializedObject(passenger);
            fields.FindProperty("body").objectReferenceValue = body;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        static PersonBody NewBody(Transform parent, string name, bool mine, WalkingPerson person)
        {
            var body = new GameObject(name).AddComponent<PersonBody>();
            body.transform.SetParent(parent, false);
            var fields = new SerializedObject(body);
            fields.FindProperty("person").objectReferenceValue = person;
            fields.FindProperty("material").objectReferenceValue = Skin;
            fields.FindProperty("isMine").boolValue = mine;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return body;
        }
    }
}
