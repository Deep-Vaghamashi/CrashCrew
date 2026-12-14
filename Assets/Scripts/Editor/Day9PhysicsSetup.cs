using UnityEngine;
using UnityEditor;
using Unity.Netcode.Components;

public static class Day9PhysicsSetup
{
    private const string PrefabPath = "Assets/Prefabs/Player/PlayerCar.prefab";

    [MenuItem("CrashCrew/Day 9/Configure PlayerCar Physics", true)]
    private static bool CanConfigure() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem("CrashCrew/Day 9/Configure PlayerCar Physics")]
    public static void Configure()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var networkTransform = root.GetComponent<NetworkTransform>();
            var body = root.GetComponent<Rigidbody>();
            var health = root.GetComponent<PlayerHealth>();
            if (networkTransform == null || body == null || health == null)
                throw new System.InvalidOperationException("PlayerCar requires NetworkTransform, Rigidbody and PlayerHealth.");
            networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            networkTransform.Interpolate = true;
            body.isKinematic = false;
            body.useGravity = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            if (root.GetComponent<NetworkRigidbody>() == null)
                root.AddComponent<NetworkRigidbody>();
            var settings = new SerializedObject(health);
            settings.FindProperty("maxHealth").floatValue = 100f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("CrashCrew Day 9: PlayerCar configured. Verify prefab, enable Arena walls, and test both players.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
