using UnityEngine;

/// <summary>
/// The secret ending: if the garage door AND the Living Room front door are both standing open when the player
/// escapes (out of the garage or out of the front door), EndingScene3 plays instead of that exit's normal ending.
/// GarageDoor and the front door's exit trigger (StairTravel with Stop Clock) record their doors opening here,
/// through RoomTravel, so it carries across rooms and is cleared with the rest of the run.
/// </summary>
public static class SecretEnding
{
    public const string Scene = "EndingScene3";
    public const string GarageDoorOpen = "Escape.GarageDoorOpen";
    public const string FrontDoorOpen = "Escape.FrontDoorOpen";

    public static bool BothDoorsOpen =>
        RoomTravel.IsRemembered(GarageDoorOpen) && RoomTravel.IsRemembered(FrontDoorOpen);

    /// <summary>The scene to play on escaping: EndingScene3 if both doors are open, otherwise `normalEnding`.</summary>
    public static string Pick(string normalEnding)
    {
        if (!BothDoorsOpen)
            return normalEnding;
        if (!Application.CanStreamedLevelBeLoaded(Scene))
        {
            Debug.LogWarning($"SecretEnding: both doors are open but {Scene} isn't in the build list; playing {normalEnding}.");
            return normalEnding;
        }
        return Scene;
    }
}
