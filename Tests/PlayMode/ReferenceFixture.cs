using UnityEngine;
namespace RiseOn.Outline.RenderTests {
    public static class ReferenceFixture {
        // The reference package requires its serialized shader before Awake.
        public static T Add<T>(GameObject owner,string shaderName) where T : MonoBehaviour {
            var active=owner.activeSelf; owner.SetActive(false);
            try {
                var component=owner.AddComponent<T>();
                #if UNITY_EDITOR
                var serialized=new UnityEditor.SerializedObject(component);
                var shader=serialized.FindProperty("shader");
                shader.objectReferenceValue=Shader.Find(shaderName); serialized.ApplyModifiedPropertiesWithoutUndo();
                #endif
                return component;
            } finally {owner.SetActive(active);}
        }
    }
}