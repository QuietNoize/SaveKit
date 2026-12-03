namespace QuietNoize.SaveKit.Tests
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.TestTools;
    using Object = UnityEngine.Object;

    /// <summary>
    /// Destroys everything a PlayMode test created, including the tombstones that
    /// SaveKit leaves behind when a handler object is destroyed.
    /// </summary>
    internal abstract class SaveKitPlayModeTestBase
    {
        private readonly List<GameObject> m_created = new List<GameObject>();

        protected GameObject Track(GameObject go)
        {
            m_created.Add(go);
            return go;
        }

        protected T Track<T>(T component) where T : Component
        {
            m_created.Add(component.gameObject);
            return component;
        }

        [UnityTearDown]
        public IEnumerator BaseTearDown()
        {
            foreach (GameObject go in m_created)
            {
                if (go != null)
                    Object.Destroy(go);
            }

            m_created.Clear();

            // Destruction is processed at the end of the frame; handlers spawn tombstones in OnDestroy.
            yield return null;

            SaveKitTestUtil.DestroyAllTombstones();

            yield return null;
        }
    }
}
