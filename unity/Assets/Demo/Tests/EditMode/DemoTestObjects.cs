namespace HtnGraph.Demo.Tests
{
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>Creates GameObjects for a test and destroys them afterwards.</summary>
    internal sealed class DemoTestObjects
    {
        private readonly List<Object> _created = new List<Object>();

        public T Add<T>(string name)
            where T : Component
        {
            var gameObject = new GameObject(name);
            _created.Add(gameObject);
            return gameObject.AddComponent<T>();
        }

        public void DestroyAll()
        {
            foreach (var created in _created)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }

            _created.Clear();
        }
    }
}
