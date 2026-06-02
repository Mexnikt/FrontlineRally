using System;
using UnityEngine;

namespace StixGames.GrassShader
{
    #if UNITY_2018_3_OR_NEWER
    [ExecuteAlways]
    #else
    [ExecuteInEditMode]
    #endif
    public class GrassDensityCenterOverride : MonoBehaviour
    {
        private static GrassDensityCenterOverride _instance;
        private static readonly int DensityCenterOverride = Shader.PropertyToID("_GrassDensityCenterOverride");

        private Transform _t;

        private void Awake()
        {
            _t = transform;
        }
        private void OnEnable()
        {
            if (_instance != null)
            {
                Debug.LogError("Multiple Grass Density Center Override scripts were found. This will lead to problems.", this);
                return;
            }

            _instance = this;
            Shader.EnableKeyword("GRASS_DENSITY_CENTER_OVERRIDE");
        }

        private void OnDisable()
        {
            if (_instance != this)
            {
                return;
            }

            Shader.DisableKeyword("GRASS_DENSITY_CENTER_OVERRIDE");
            _instance = null;
        }

        public void LateUpdate()
        {
            if (_instance != this)
            {
                return;
            }

            Shader.SetGlobalVector(DensityCenterOverride, _t.position);
        }
    }
}