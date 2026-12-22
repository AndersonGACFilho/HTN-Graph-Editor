namespace HtnGraph.Editor
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Planning;
    using HtnGraph.Unity;
    using UnityEditor;
    using UnityEditor.UIElements;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>Dropdown for [SerializeReference] MethodSelectionOption fields.</summary>
    [CustomPropertyDrawer(typeof(MethodSelectionOption), useForChildren: true)]
    public sealed class MethodSelectionOptionDrawer : PropertyDrawer
    {
        private const string DefaultLabel = "Depth First (default)";

        /// <inheritdoc/>
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = new VisualElement();
            var choices = ListChoices();
            var labels = choices.Select(choice => choice.Label).ToList();
            var dropdown = new DropdownField(property.displayName, labels, 0) { value = CurrentLabel(property, choices) };
            var fields = new VisualElement();
            var warning = new HelpBox(string.Empty, HelpBoxMessageType.Warning);
            root.Add(dropdown);
            root.Add(fields);
            root.Add(warning);
            DrawFields(property, fields, warning);
            dropdown.RegisterValueChangedCallback(change =>
            {
                var choice = choices.FirstOrDefault(c => c.Label == change.newValue);
                if (choice == null)
                {
                    return;
                }

                Assign(property, choice);
                DrawFields(property, fields, warning);
            });
            return root;
        }

        /// <inheritdoc/>
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var choices = ListChoices();
            var labels = choices.Select(choice => choice.Label).ToArray();
            var current = Array.IndexOf(labels, CurrentLabel(property, choices));
            var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            var shown = Math.Max(current, 0);
            var selected = EditorGUI.Popup(line, label.text, shown, labels);
            if (selected != shown)
            {
                Assign(property, choices[selected]);
            }

            var y = line.yMax + EditorGUIUtility.standardVerticalSpacing;
            foreach (var child in Children(property))
            {
                var height = EditorGUI.GetPropertyHeight(child, true);
                EditorGUI.PropertyField(new Rect(position.x, y, position.width, height), child, true);
                y += height + EditorGUIUtility.standardVerticalSpacing;
            }
        }

        /// <inheritdoc/>
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight + Children(property)
                .Sum(child => EditorGUI.GetPropertyHeight(child, true) + EditorGUIUtility.standardVerticalSpacing);
        }

        /// <summary>
        /// Every concrete option except SerializedStrategyOption, then every concrete [Serializable] strategy
        /// with a public parameterless constructor (wrapped when chosen); options first, each group by label.
        /// </summary>
        /// <returns>The choices.</returns>
        internal static IReadOnlyList<Choice> ListChoices()
        {
            var options = TypeCache.GetTypesDerivedFrom<MethodSelectionOption>()
                .Where(type => !type.IsAbstract && !type.ContainsGenericParameters && type != typeof(SerializedStrategyOption)
                    && type.GetConstructor(Type.EmptyTypes) != null)
                .Select(type => new Choice(Label(type, "Option"), type, false))
                .OrderBy(choice => choice.Type == typeof(DepthFirstOption) ? 0 : 1)
                .ThenBy(choice => choice.Label, StringComparer.Ordinal);
            var strategies = TypeCache.GetTypesDerivedFrom<IMethodSelectionStrategy>()
                .Where(type => !type.IsAbstract && !type.IsInterface && !type.ContainsGenericParameters && type.IsSerializable
                    && type.GetConstructor(Type.EmptyTypes) != null)
                .Select(type => new Choice(Label(type, "Strategy"), type, true))
                .OrderBy(choice => choice.Label, StringComparer.Ordinal);
            return options.Concat(strategies).ToList();
        }

        private static string Label(Type type, string suffix)
        {
            var name = type.Name.EndsWith(suffix, StringComparison.Ordinal) ? type.Name.Substring(0, type.Name.Length - suffix.Length) : type.Name;
            return ObjectNames.NicifyVariableName(name);
        }

        private static string CurrentLabel(SerializedProperty property, IReadOnlyList<Choice> choices)
        {
            var value = property.managedReferenceValue;
            if (value == null)
            {
                return DefaultLabel;
            }

            var type = value is SerializedStrategyOption wrapped && wrapped.Strategy != null ? wrapped.Strategy.GetType() : value.GetType();
            return choices.FirstOrDefault(choice => choice.Type == type)?.Label ?? type.Name;
        }

        private static void Assign(SerializedProperty property, Choice choice)
        {
            var instance = Activator.CreateInstance(choice.Type);
            property.serializedObject.Update();
            property.managedReferenceValue = choice.Wraps
                ? new SerializedStrategyOption((IMethodSelectionStrategy)instance)
                : instance;
            property.serializedObject.ApplyModifiedProperties();
        }

        private static void DrawFields(SerializedProperty property, VisualElement fields, HelpBox warning)
        {
            fields.Clear();
            property.serializedObject.Update();
            foreach (var child in Children(property))
            {
                var field = new PropertyField(child);
                field.Bind(property.serializedObject);
                fields.Add(field);
            }

            var unknown = UnknownMethodIds(property);
            warning.text = unknown.Count == 0 ? string.Empty : "Methods not in the domain: " + string.Join(", ", unknown);
            warning.style.display = unknown.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static IEnumerable<SerializedProperty> Children(SerializedProperty property)
        {
            var end = property.GetEndProperty();
            var child = property.Copy();
            if (!child.NextVisible(true))
            {
                yield break;
            }

            while (!SerializedProperty.EqualContents(child, end))
            {
                yield return child.Copy();
                if (!child.NextVisible(false))
                {
                    yield break;
                }
            }
        }

        private static IReadOnlyList<string> UnknownMethodIds(SerializedProperty property)
        {
            if (!(property.managedReferenceValue is DeclaredHeuristicOption option))
            {
                return Array.Empty<string>();
            }

            var source = property.serializedObject.FindProperty("_domain")?.objectReferenceValue as DomainSource;
            if (source == null)
            {
                return Array.Empty<string>();
            }

            try
            {
                return option.FindUnknownMethodIds(source.Domain);
            }
            catch (Exception exception) when (exception is DomainDefinitionException || exception is InvalidOperationException)
            {
                return Array.Empty<string>();
            }
        }

        /// <summary>One dropdown entry.</summary>
        internal sealed class Choice
        {
            public Choice(string label, Type type, bool wraps)
            {
                Label = label;
                Type = type;
                Wraps = wraps;
            }

            /// <summary>Text shown in the dropdown.</summary>
            public string Label { get; }

            /// <summary>Option or strategy type.</summary>
            public Type Type { get; }

            /// <summary>Whether the type is a strategy wrapped in SerializedStrategyOption.</summary>
            public bool Wraps { get; }
        }
    }
}
