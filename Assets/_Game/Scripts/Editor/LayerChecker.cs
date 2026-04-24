#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

public static class LayerChecker
{
    [MenuItem("Tools/Check Layers")]
    public static void Check()
    {
        for (int i = 0; i < 32; i++)
        {
            string layerName = LayerMask.LayerToName(i);
            if (!string.IsNullOrEmpty(layerName))
            {
                Debug.Log($"Layer {i}: {layerName}");
            }
        }
    }
}
#endif
