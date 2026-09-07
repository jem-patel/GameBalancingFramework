using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameBalancer.Framework
{
    internal static class BalancerEditorUtility
    {
        internal static T Require<T>(VisualElement root, string name) where T : VisualElement
        {
            T element = root.Q<T>(name);
            if (element == null)
                throw new InvalidOperationException($"UI element '{name}' ({typeof(T).Name}) was not found.");
            return element;
        }

        internal static void MarkDirty(UnityEngine.Object target)
        {
            if (target != null)
                EditorUtility.SetDirty(target);
        }

        internal static List<string> GetBalancerFieldNames(UnityEngine.Object scriptObject)
        {
            var result = new List<string>();
            if (!(scriptObject is MonoScript script))
                return result;

            Type type = script.GetClass();
            if (type == null)
                return result;

            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (Attribute.IsDefined(field, typeof(BalancerAttribute)))
                    result.Add(field.Name);
            }

            return result;
        }
    }
}
