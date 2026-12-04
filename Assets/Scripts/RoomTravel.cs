using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Remembers things across scene loads while the player moves between rooms (Boiler Room and Garage):
/// which SpawnPoint to arrive at in the next scene, and which one-off changes have already happened
/// (like a vent cover that's been taken off), so going back to a room doesn't undo them.
/// Cleared when Play mode or the game starts.
/// </summary>
public static class RoomTravel
{
    private static string arrivalPoint;
    private static readonly HashSet<string> remembered = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnStart()
    {
        arrivalPoint = null;
        remembered.Clear();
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

    public static void Remember(string key)
    {
        if (!string.IsNullOrEmpty(key))
            remembered.Add(key);
    }

    public static bool IsRemembered(string key) => !string.IsNullOrEmpty(key) && remembered.Contains(key);
}
