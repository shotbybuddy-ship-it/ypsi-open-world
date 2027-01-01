using LilYpsi.Net;
using LilYpsi.Player;
using LilYpsi.Vehicles;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Make The Car Of Other Players. A copy of our own car with only its looks: no engine, no driver's input
    /// and nothing to bump into. Run it again after changing the car.
    /// </summary>
    public static class RemoteCarMaker
    {
        public const string Path = "Assets/_Project/Prefabs/RemoteCar.prefab";

        [MenuItem("Lil Ypsi/Make The Car Of Other Players")]
        public static RemoteCar Make()
        {
            GameObject car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/TestCar.prefab"));
            car.name = "RemoteCar";
            var remote = car.AddComponent<RemoteCar>();
            var from = new SerializedObject(car.GetComponent<CarController>());
            var to = new SerializedObject(remote);
            to.FindProperty("wheelRadius").floatValue = from.FindProperty("wheelRadius").floatValue;
            SerializedProperty wheels = from.FindProperty("wheels"), copy = to.FindProperty("wheels");
            copy.arraySize = wheels.arraySize;
            for (int i = 0; i < wheels.arraySize; i++) copy.GetArrayElementAtIndex(i).objectReferenceValue = wheels.GetArrayElementAtIndex(i).objectReferenceValue;
            to.ApplyModifiedPropertiesWithoutUndo();
            Object.DestroyImmediate(car.GetComponent<PlayerCarInput>());
            Object.DestroyImmediate(car.GetComponent<CarController>());
            foreach (Collider part in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(part);
            foreach (Rigidbody part in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(part);
            GameObject made = PrefabUtility.SaveAsPrefabAsset(car, Path);
            Object.DestroyImmediate(car);
            return made.GetComponent<RemoteCar>();
        }
    }
}
