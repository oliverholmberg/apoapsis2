using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputManager : MonoBehaviour
{
    public static InputManager Instance { get; private set; }

    // Drag
    public float dragSensitivity = 0.15f;

    public bool IsThrustingTouch => thrustPointer != NoPointer;
    public bool IsThrustingKeyboard => Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
    // Which on-screen thrust button is held: 0 = left, 1 = right, -1 = none
    public int ActiveThrustButton { get; private set; } = -1;
    public float DragDelta { get; private set; }
    // Set by the tutorial to hold the rocket on the pad until the player has aimed
    public bool ThrustLocked { get; set; }

    const int NoPointer = -1;
    const int MousePointer = -2; // touch ids are always positive

    ThrustButtons thrustButtons;

    // Each pointer (finger or mouse) is either thrusting or dragging, decided by
    // where it first went down, so one thumb can hold thrust while the other rotates.
    int thrustPointer = NoPointer;
    int dragPointer = NoPointer;
    Vector2 lastDragPos;
    List<int> activePointers = new List<int>();
    List<int> previousPointers = new List<int>();

    void Awake()
    {
        Instance = this;

        // Child object so the buttons are torn down together with the InputManager
        var buttonsObj = new GameObject("ThrustButtons");
        buttonsObj.transform.SetParent(transform, false);
        thrustButtons = buttonsObj.AddComponent<ThrustButtons>();
    }

    void Update()
    {
        DragDelta = 0f;

        // Keyboard — always works
        if (Keyboard.current != null)
        {
            if (Keyboard.current.leftArrowKey.isPressed) DragDelta += 1f;
            if (Keyboard.current.rightArrowKey.isPressed) DragDelta -= 1f;
            DragDelta *= 60f * Time.deltaTime;
        }

        activePointers.Clear();

        // Touch
        if (Touchscreen.current != null)
        {
            foreach (var touch in Touchscreen.current.touches)
            {
                if (!touch.press.isPressed) continue;
                HandlePointer(touch.touchId.ReadValue(), touch.position.ReadValue());
            }
        }

        // Mouse fallback
        if (activePointers.Count == 0 && Mouse.current != null && Mouse.current.leftButton.isPressed)
            HandlePointer(MousePointer, Mouse.current.position.ReadValue());

        // Release anything whose pointer lifted this frame
        if (!activePointers.Contains(thrustPointer))
        {
            thrustPointer = NoPointer;
            ActiveThrustButton = -1;
        }
        if (!activePointers.Contains(dragPointer))
            dragPointer = NoPointer;

        (previousPointers, activePointers) = (activePointers, previousPointers);
    }

    void HandlePointer(int id, Vector2 screenPos)
    {
        activePointers.Add(id);

        bool justPressed = !previousPointers.Contains(id);
        if (justPressed)
        {
            int button = thrustButtons != null ? thrustButtons.HitTest(screenPos) : -1;
            if (button >= 0)
            {
                // A press that starts on a button only ever thrusts, never drags
                if (thrustPointer == NoPointer)
                {
                    thrustPointer = id;
                    ActiveThrustButton = button;
                }
            }
            else if (dragPointer == NoPointer)
            {
                dragPointer = id;
                lastDragPos = screenPos;
            }
            return;
        }

        if (id == dragPointer)
        {
            float dx = screenPos.x - lastDragPos.x;
            DragDelta += dx * dragSensitivity;
            lastDragPos = screenPos;
        }
    }

    public bool IsThrusting()
    {
        return !ThrustLocked && (IsThrustingKeyboard || IsThrustingTouch);
    }
}
