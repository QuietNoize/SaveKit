namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using System;
    using System.Collections;
    using System.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;

    internal sealed class SceneLoaderTests : SaveKitPlayModeTestBase
    {
        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
        }

        [Test]
        public void InitialState_IsNotBusyAndNotTransitioning()
        {
            Assert.IsFalse(SceneLoader.IsBusy);
            Assert.IsFalse(SceneLoader.IsSceneTransitionInProgress);
        }

        [Test]
        public void GetLoadedSceneNames_WithoutDontDestroyOnLoad_ReturnsActiveSceneOnly()
        {
            string[] scenes = SceneLoader.GetLoadedSceneNames(acrossScenesIncluded: false);

            Assert.IsNotEmpty(scenes);
            CollectionAssert.Contains(scenes, SceneManager.GetActiveScene().name);
            CollectionAssert.DoesNotContain(scenes, SceneLoader.DontDestroyOnLoadSceneName);
        }

        [Test]
        public void GetLoadedSceneNames_WithDontDestroyOnLoadHandler_IncludesDontDestroyOnLoad()
        {
            GameObjectSaveHandler handler = SaveKitTestUtil.CreateSaveObject("DDOL_Handler", 0, out _);
            GameObject go = Track(handler.gameObject);
            UnityEngine.Object.DontDestroyOnLoad(go);

            string[] scenes = SceneLoader.GetLoadedSceneNames(acrossScenesIncluded: true);

            CollectionAssert.Contains(scenes, SceneLoader.DontDestroyOnLoadSceneName);
        }

        [Test]
        public void LoadScenesWithoutStateAsync_NullSceneNames_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => SceneLoader.LoadScenesWithoutStateAsync(null));
        }

        [Test]
        public void LoadScenesWithoutStateAsync_NoValidSceneNames_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() =>
                SceneLoader.LoadScenesWithoutStateAsync(new[] { "", "   ", SceneLoader.DontDestroyOnLoadSceneName }));
        }

        [UnityTest]
        public IEnumerator UnloadSceneAsync_NotLoadedScene_FaultsAndRaisesEvents()
        {
            int started = 0;
            int completed = 0;
            Action onStart = () => started++;
            Action onComplete = () => completed++;

            SceneLoader.OnUnloadStarted += onStart;
            SceneLoader.OnUnloadCompleted += onComplete;

            try
            {
                Task task = SceneLoader.UnloadSceneAsync("MissingScene_" + Guid.NewGuid().ToString("N"));
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
                Assert.AreEqual(1, started);
                Assert.AreEqual(1, completed);
                Assert.IsFalse(SceneLoader.IsBusy);
            }
            finally
            {
                SceneLoader.OnUnloadStarted -= onStart;
                SceneLoader.OnUnloadCompleted -= onComplete;
            }
        }

        [UnityTest]
        public IEnumerator UnloadSceneAsync_LastLoadedScene_FaultsWithInvalidOperation()
        {
            if (SceneManager.sceneCount > 1)
                Assert.Ignore("More than one scene is currently loaded in the test runner.");

            int started = 0;
            int completed = 0;
            Action onStart = () => started++;
            Action onComplete = () => completed++;

            SceneLoader.OnUnloadStarted += onStart;
            SceneLoader.OnUnloadCompleted += onComplete;

            try
            {
                string activeSceneName = SceneManager.GetActiveScene().name;
                Task task = SceneLoader.UnloadSceneAsync(activeSceneName);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
                StringAssert.Contains("last loaded scene", task.Exception.GetBaseException().Message);
                Assert.AreEqual(1, started);
                Assert.AreEqual(1, completed);
                Assert.IsFalse(SceneLoader.IsBusy);
            }
            finally
            {
                SceneLoader.OnUnloadStarted -= onStart;
                SceneLoader.OnUnloadCompleted -= onComplete;
            }
        }

        [UnityTest]
        public IEnumerator LoadSceneAsync_NonExistentScene_FaultsRaisesEventsAndClearsBusy()
        {
            LogAssert.ignoreFailingMessages = true;

            int started = 0;
            int completed = 0;
            Action onStart = () => started++;
            Action onComplete = () => completed++;

            SceneLoader.OnLoadStarted += onStart;
            SceneLoader.OnLoadCompleted += onComplete;

            try
            {
                Task task = SceneLoader.LoadSceneAsync("MissingScene_" + Guid.NewGuid().ToString("N"));
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
                Assert.AreEqual(1, started);
                Assert.AreEqual(1, completed);
                Assert.IsFalse(SceneLoader.IsBusy);
                Assert.IsFalse(SceneLoader.IsSceneTransitionInProgress);
            }
            finally
            {
                SceneLoader.OnLoadStarted -= onStart;
                SceneLoader.OnLoadCompleted -= onComplete;
            }
        }

        [UnityTest]
        public IEnumerator LoadSceneAdditiveAsync_NonExistentScene_FaultsRaisesEventsAndClearsBusy()
        {
            LogAssert.ignoreFailingMessages = true;

            int started = 0;
            int completed = 0;
            Action onStart = () => started++;
            Action onComplete = () => completed++;

            SceneLoader.OnLoadAdditiveStarted += onStart;
            SceneLoader.OnLoadAdditiveCompleted += onComplete;

            try
            {
                Task task = SceneLoader.LoadSceneAdditiveAsync("MissingScene_" + Guid.NewGuid().ToString("N"));
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
                Assert.AreEqual(1, started);
                Assert.AreEqual(1, completed);
                Assert.IsFalse(SceneLoader.IsBusy);
                Assert.IsFalse(SceneLoader.IsSceneTransitionInProgress);
            }
            finally
            {
                SceneLoader.OnLoadAdditiveStarted -= onStart;
                SceneLoader.OnLoadAdditiveCompleted -= onComplete;
            }
        }
    }
}
