using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Remembers things across scene loads while the player moves between rooms (Boiler Room and Garage):
/// which SpawnPoint to arrive at in the next scene, and which one-off changes have already happened
/// (a vent cover taken off, a lockbox opened, a puzzle solved), so going back to a room doesn't undo them.
/// Cleared when Play mode or the game starts, and when the main menu loads (GameController).
/// </summary>
public static class RoomTravel
{
    private static string arrivalPoint;
    private static string onwardScene, onwardArrival;
    private static readonly HashSet<string> remembered = new HashSet<string>();
    private static readonly Dictionary<string, int> numbers = new Dictionary<string, int>();
    private static readonly Dictionary<string, Pose> poses = new Dictionary<string, Pose>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        arrivalPoint = null;
        onwardScene = onwardArrival = null;
        remembered.Clear();
        numbers.Clear();
        poses.Clear();
    }

    /// <summary>Call just before loading the next scene: the SpawnPoint with this id will place the player.</summary>
    public static void SetArrival(string spawnPointId) => arrivalPoint = spawnPointId;

    /// <summary>True (once) if the player is arriving at the SpawnPoint with this id.</summary>
    public static bool ConsumeArrival(string spawnPointId)
    {
        if (string.IsNullOrEmpty(spawnPointId) || arrivalPoint != spawnPointId)
            return false;
        arrivalPoint = null;
        return true;
    }

    /// <summary>
    /// Fade out and travel to destination (arriving at the SpawnPoint arrival), passing through viaScene on the way
    /// (e.g. the crawl through the vent). viaScene calls TakeOnward to find out where to go next.
    /// Empty or missing viaScene = go straight to destination.
    /// </summary>
    public static void GoVia(string viaScene, string destination, string arrival, float fadeDuration)
    {
        if (!string.IsNullOrEmpty(viaScene) && Application.CanStreamedLevelBeLoaded(viaScene))
        {
            onwardScene = destination;
            onwardArrival = arrival;
            arrivalPoint = null;
            ScreenFader.FadeAndLoad(viaScene, fadeDuration);
            return;
        }
        SetArrival(arrival);
        ScreenFader.FadeAndLoad(destination, fadeDuration);
    }

    /// <summary>In a pass-through scene: where the player was heading (once). False if they didn't come via GoVia.</summary>
    public static bool TakeOnward(out string scene, out string arrival)
    {
        scene = onwardScene;
        arrival = onwardArrival;
        onwardScene = onwardArrival = null;
        return !string.IsNullOrEmpty(scene);
    }

    public static void Remember(string key)
    {
        if (!string.IsNullOrEmpty(key))
            remembered.Add(key);
    }

    public static bool IsRemembered(string key) => !string.IsNullOrEmpty(key) && remembered.Contains(key);

    public static void RememberNumber(string key, int value) => numbers[key] = value;

    public static int RecallNumber(string key) => numbers.TryGetValue(key, out int value) ? value : 0;

    public static void RememberPose(Transform target) =>
        poses[KeyFor(target, "pose")] = new Pose(target.localPosition, target.localRotation);

    /// <summary>Puts target back where RememberPose last saw it. False if it was never saved.</summary>
    public static bool RecallPose(Transform target)
    {
        if (!poses.TryGetValue(KeyFor(target, "pose"), out Pose pose))
            return false;
        target.SetLocalPositionAndRotation(pose.position, pose.rotation);
        return true;
    }

    /// <summary>A key unique to this component in its scene, for puzzles that remember being solved.</summary>
    public static string KeyFor(Component component, string state = "solved")
    {
        string path = component.name;
        for (Transform parent = component.transform.parent; parent != null; parent = parent.parent)
            path = parent.name + "/" + path;
        return $"{component.gameObject.scene.name}/{path}/{component.GetType().Name}/{state}";
    }
}
