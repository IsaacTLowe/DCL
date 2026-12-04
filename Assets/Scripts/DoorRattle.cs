using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// A door that won't open: clicking it with the crosshair plays a rattle and gives it a little shake.
/// Goes on the door's root; any collider under it counts as the door.
/// If the same object has a GarageDoor, it only rattles while that door is still shut.
/// Built by Vigil > Set Up Door Rattles.
/// </summary>
public class DoorRattle : MonoBehaviour
{
    [SerializeField] private AudioClip rattleSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.9f;
    [SerializeField, Min(0.1f)] private float interactionDistance = 3f;

    [Header("Shake")]
    [Tooltip("How far the door knocks back and forth in its frame (meters, along its local Z).")]
    [SerializeField, Min(0f)] private float shakeDistance = 0.004f;
    [SerializeField, Min(0.05f)] private float shakeTime = 0.3f;
    [SerializeField, TextArea(1, 3)] private string message = "";

    public UnityEvent onRattled;

    private PlayerController playerController;
    private GarageDoor garageDoor;
    private AudioSource source;
    private bool busy;

    private void Awake()
    {
        garageDoor = GetComponent<GarageDoor>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = 1.5f;
        source.maxDistance = 20f;
    }

    private void Update()
    {
        if (busy)
            return;
        if (garageDoor != null && (garageDoor.IsOpening || garageDoor.IsOpen))
            return;

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
            return;

        // Another UI owns the mouse.
        if (ItemInspector.IsOpen)
            return;
        playerController ??= FindAnyObjectByType<PlayerController>();
        if (playerController != null && !playerController.enabled)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));   // crosshair
        if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance, ~0, QueryTriggerInteraction.Ignore))
            return;
        Transform hitTransform = hit.collider.transform;
        if (hitTransform != transform && !hitTransform.IsChildOf(transform))
            return;

        Rattle();
    }

    /// <summary>Plays the rattle now. Also callable from a UnityEvent.</summary>
    public void Rattle()
    {
        if (busy)
            return;
        StartCoroutine(RattleRoutine());
    }

    private IEnumerator RattleRoutine()
    {
        busy = true;
        if (rattleSound != null)
            source.PlayOneShot(rattleSound, volume);
        if (!string.IsNullOrEmpty(message))
            ItemInspector.ShowMessage(message);
        onRattled?.Invoke();

        Vector3 rest = transform.localPosition;
        Vector3 axis = transform.localRotation * Vector3.forward;
        float t = 0f;
        while (t < shakeTime)
        {
            t += Time.deltaTime;
            float fade = 1f - Mathf.Clamp01(t / shakeTime);
            transform.localPosition = rest + axis * (Mathf.Sin(t * 70f) * shakeDistance * fade);
            yield return null;
        }
        transform.localPosition = rest;

        // Don't let it be spammed faster than the sound.
        float remaining = rattleSound != null ? rattleSound.length - shakeTime : 0f;
        if (remaining > 0f)
            yield return new WaitForSeconds(remaining);
        busy = false;
    }
}
