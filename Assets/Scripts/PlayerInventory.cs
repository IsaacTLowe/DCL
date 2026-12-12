using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The items the player is carrying, by id ("screwdriver"), and which one is selected (1-6 / scroll).
/// Shown in the inventory bar. Carries over between scenes; resets when the main menu loads (new run).
/// </summary>
public static class PlayerInventory
{
    public readonly struct Item
    {
        public readonly string Id;
        public readonly string DisplayName;

        public Item(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }
    }

    private static readonly List<Item> items = new List<Item>();
    private static int selectedIndex;

    public static event Action Changed;
    public static IReadOnlyList<Item> Items => items;
    public static int SelectedIndex => selectedIndex;
    public static string SelectedId => selectedIndex < items.Count ? items[selectedIndex].Id : null;

    public static bool Has(string id) => items.Exists(item => item.Id == id);

    public static bool Add(string id, string displayName)
    {
        if (string.IsNullOrEmpty(id) || Has(id))
            return false;
        items.Add(new Item(id, string.IsNullOrEmpty(displayName) ? id : displayName));
        Changed?.Invoke();
        return true;
    }

    public static bool Remove(string id)
    {
        if (items.RemoveAll(item => item.Id == id) == 0)
            return false;
        selectedIndex = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, items.Count - 1));
        Changed?.Invoke();
        return true;
    }

    public static void Select(int index)
    {
        if (index < 0 || index >= items.Count || index == selectedIndex)
            return;
        selectedIndex = index;
        Changed?.Invoke();
    }

    public static void Select(string id) => Select(items.FindIndex(item => item.Id == id));

    public static void Clear()
    {
        if (items.Count == 0)
            return;
        items.Clear();
        selectedIndex = 0;
        Changed?.Invoke();
    }

    // Runs at the start of Play mode, even with domain reload turned off.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        items.Clear();
        selectedIndex = 0;
        Changed = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single && scene.buildIndex == 0)
            Clear();
    }
}
