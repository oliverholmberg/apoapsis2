using UnityEditor;
using UnityEngine;

// Editor shortcut for replaying the first-level tutorial while testing.
public static class TutorialMenu
{
    [MenuItem("Apoapsis/Reset Tutorial")]
    static void ResetTutorial()
    {
        Tutorial.ResetProgress();
        Debug.Log("Tutorial reset: it will show the next time level 1-1 loads.");
    }
}
