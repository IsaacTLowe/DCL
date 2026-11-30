using System;
using UnityEngine;
using UnityEngine.Events;

public class BreakerPanel : MonoBehaviour
{
    [SerializeField] private InspectPart[] switches;
    [SerializeField] private bool[] correctOn;
    [SerializeField] private InspectPart mainSwitch;
    [SerializeField] private float onAngle = 25f;
    [SerializeField] private float offAngle = -25f;
    [SerializeField] private float flipTime = 0.15f;
    [SerializeField] private AudioClip clickSound;
    public UnityEvent onPowered;

    private bool[] isOn;
    private bool powered;
    private bool busy;

    private void Awake()
    {
        isOn = new bool[switches.Length];
        for (int i = 0; i < switches.Length; i++)
        {
            int index = i;
            SetAngle(switches[i].transform, offAngle);
            switches[i].onUsed.AddListener(() => Flip(index));
        }
        SetAngle(mainSwitch.transform, offAngle);
        mainSwitch.onUsed.AddListener(FlipMain);
    }

    private void Flip(int index)
    {
        if (busy || powered)
            return;
        isOn[index] = !isOn[index];
        float from = isOn[index] ? offAngle : onAngle;
        float to = isOn[index] ? onAngle : offAngle;
        Turn(switches[index].transform, from, to, null);
    }

    private void FlipMain()
    {
        if (busy || powered)
            return;
        Turn(mainSwitch.transform, offAngle, onAngle, () =>
        {
            if (PatternCorrect())
            {
                powered = true;
                ItemInspector.ShowMessage("The lights hum on. Power is back.");
                onPowered?.Invoke();
            }
            else
            {
                ItemInspector.ShowMessage("CLUNK. The main trips back off.");
                Turn(mainSwitch.transform, onAngle, offAngle, null);
            }
        });
    }

    private bool PatternCorrect()
    {
        for (int i = 0; i < switches.Length; i++)
            if (isOn[i] != correctOn[i])
                return false;
        return true;
    }

    private void Turn(Transform part, float from, float to, Action done)
    {
        busy = true;
        ItemInspector.PlaySound(clickSound, 1f);
        ItemInspector.AnimateMirrored(part, flipTime,
            (t, k) => SetAngle(t, Mathf.Lerp(from, to, k)),
            () =>
            {
                busy = false;
                done?.Invoke();
            });
    }

    private static void SetAngle(Transform part, float angle)
    {
        part.localRotation = Quaternion.Euler(angle, 0f, 0f);
    }
}