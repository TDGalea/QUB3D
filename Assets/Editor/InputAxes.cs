using UnityEditor;
using UnityEngine;

// Adds the input axes Pad reads on Windows and Linux: each of Unity's joystick axes 1-20 of pads 1-4,
// raw (no dead zone, gravity or inversion), as Pad.AxisName names them. Unity's own axes are kept;
// any earlier QubJoy axes are replaced.
public static class InputAxes
{
    public static void Apply () {
        Object[] found = AssetDatabase.LoadAllAssetsAtPath ("ProjectSettings/InputManager.asset");
        if (found.Length == 0) { Debug.LogError ("[InputAxes] no InputManager.asset"); return; }
        var so = new SerializedObject (found [0]);
        SerializedProperty axes = so.FindProperty ("m_Axes");
        int keep = 0;
        for (int j = 0; j < axes.arraySize; j++)
            if (!axes.GetArrayElementAtIndex (j).FindPropertyRelative ("m_Name").stringValue.StartsWith ("QubJoy")) {
                if (j != keep) axes.MoveArrayElement (j, keep);
                keep++;
            }
        axes.arraySize = keep;
        for (int p = 0; p < Pad.Pads; p++)
        for (int i = 0; i < Pad.AxisCount; i++) {
            axes.InsertArrayElementAtIndex (axes.arraySize);
            SerializedProperty a = axes.GetArrayElementAtIndex (axes.arraySize - 1);
            a.FindPropertyRelative ("m_Name").stringValue = Pad.AxisName (p, i);
            foreach (string s in new[] { "descriptiveName", "descriptiveNegativeName", "negativeButton",
                                         "positiveButton", "altNegativeButton", "altPositiveButton" })
                a.FindPropertyRelative (s).stringValue = "";
            a.FindPropertyRelative ("gravity").floatValue = 0f;
            a.FindPropertyRelative ("dead").floatValue = 0f;
            a.FindPropertyRelative ("sensitivity").floatValue = 1f;
            a.FindPropertyRelative ("snap").boolValue = false;
            a.FindPropertyRelative ("invert").boolValue = false;
            a.FindPropertyRelative ("type").intValue = 2;          // joystick axis
            a.FindPropertyRelative ("axis").intValue = i;
            a.FindPropertyRelative ("joyNum").intValue = p + 1;
        }
        if (so.ApplyModifiedPropertiesWithoutUndo ()) AssetDatabase.SaveAssets ();
    }
}
