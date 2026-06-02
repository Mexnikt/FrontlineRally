using UnityEditor;
using UnityEngine;

namespace StixGames.GrassShader
{
    [CustomEditor(typeof(GrassDensityCenterOverride))]
    [CanEditMultipleObjects]
    public class GrassDensityCenterOverrideEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            GUILayout.Label(new GUIContent("Mark this object as the center of grass density."));
            GUILayout.Label(new GUIContent("Disabling or removing this component will put the camera back to the center."));
            GUILayout.Space(10);
            GUILayout.Label(new GUIContent("There must never be more than one density center override."), EditorStyles.boldLabel);
        }
    }
}