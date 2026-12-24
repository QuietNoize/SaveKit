namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using System;
    using System.Collections;
    using System.Text.RegularExpressions;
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
        public IEnumerator UnloadSceneAdditiveAsync_NotLoadedScene_LogsWarningAndRaisesEvents()
        {
            int started = 0;
            int completed = 0;
            SceneOperation? startedOperation = null;
            SceneOperation? completedOperation = null;
            Exception completedException = null;
            Action<SceneOperation> onStart = op => { started++; startedOperation = op; };
            Action<SceneOperation, Exception> onComplete = (op, ex) => { completed++; completedOperation = op; completedException = ex; };

            SceneLoader.OnOperationStarted += onStart;
            SceneLoader.OnOperationCompleted += onComplete;

            try
            {
                LogAssert.Expect(LogType.Warning, new Regex("is not loaded\\. Skipping unload"));

                Task task = SceneLoader.UnloadSceneAdditiveAsync("MissingScene_" + Guid.NewGuid().ToString("N"));
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
                Assert.AreEqual(1, started);
                Assert.AreEqual(1, completed);
                Assert.AreEqual(SceneOperation.UnloadSceneAdditive, startedOperation);
                Assert.AreEqual(SceneOperation.UnloadSceneAdditive, completedOperation);
                Assert.IsNull(completedException);
                Assert.IsFalse(SceneLoader.IsBusy);
            }
            finally
            {
                SceneLoader.OnOperationStarted -= onStart;
                SceneLoader.OnOperationCompleted -= onComplete;
            }
        }

        [UnityTest]
        public IEnumerator UnloadSceneAdditiveAsync_LastLoadedScene_LogsWarningAndSkips()
        {
            if (SceneManager.sceneCount > 1)
                Assert.Ignore("More than one scene is currently loaded in the test runner.");

            int started = 0;
            int completed = 0;
            SceneOperation? startedOperation = null;
            SceneOperation? completedOperation = null;
            Exception completedException = null;
            Action<SceneOperation> onStart = op => { started++; startedOperation = op; };
            Action<SceneOperation, Exception> onComplete = (op, ex) => { completed++; completedOperation = op; completedException = ex; };

            SceneLoader.OnOperationStarted += onStart;
            SceneLoader.OnOperationCompleted += onComplete;

            try
            {
                LogAssert.Expect(LogType.Warning, new Regex("last loaded scene"));

                string activeSceneName = SceneManager.GetActiveScene().name;
                Task task = SceneLoader.UnloadSceneAdditiveAsync(activeSceneName);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
                Assert.AreEqual(1, started);
                Assert.AreEqual(1, completed);
                Assert.AreEqual(SceneOperation.UnloadSceneAdditive, startedOperation);
                Assert.AreEqual(SceneOperation.UnloadSceneAdditive, completedOperation);
                Assert.IsNull(completedException);
                Assert.IsFalse(SceneLoader.IsBusy);
            }
            finally
            {
                SceneLoader.OnOperationStarted -= onStart;
                SceneLoader.OnOperationCompleted -= onComplete;
            }
        }

        [UnityTest]
        public IEnumerator LoadSceneAsync_NonExistentScene_FaultsRaisesEventsAndClearsBusy()
        {
            LogAssert.ignoreFailingMessages = true;

            int started = 0;
            int completed = 0;
            SceneOperation? startedOperation = null;
            SceneOperation? completedOperation = null;
            Exception completedException = null;
            Action<SceneOperation> onStart = op => { started++; startedOperation = op; };
            Action<SceneOperation, Exception> onComplete = (op, ex) => { completed++; completedOperation = op; completedException = ex; };

            SceneLoader.OnOperationStarted += onStart;
            SceneLoader.OnOperationCompleted += onComplete;

            try
            {
                Task task = SceneLoader.LoadSceneAsync("MissingScene_" + Guid.NewGuid().ToString("N"));
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
                Assert.AreEqual(1, started);
                Assert.AreEqual(1, completed);
                Assert.AreEqual(SceneOperation.LoadScene, startedOperation);
                Assert.AreEqual(SceneOperation.LoadScene, completedOperation);
                Assert.IsInstanceOf<InvalidOperationException>(completedException);
                Assert.IsFalse(SceneLoader.IsBusy);
                Assert.IsFalse(SceneLoader.IsSceneTransitionInProgress);
            }
            finally
            {
                SceneLoader.OnOperationStarted -= onStart;
                SceneLoader.OnOperationCompleted -= onComplete;
            }
        }

        [UnityTest]
        public IEnumerator LoadSceneAdditiveAsync_NonExistentScene_FaultsRaisesEventsAndClearsBusy()
        {
            LogAssert.ignoreFailingMessages = true;

            int started = 0;
            int completed = 0;
            SceneOperation? startedOperation = null;
            SceneOperation? completedOperation = null;
            Exception completedException = null;
            Action<SceneOperation> onStart = op => { started++; startedOperation = op; };
            Action<SceneOperation, Exception> onComplete = (op, ex) => { completed++; completedOperation = op; completedException = ex; };

            SceneLoader.OnOperationStarted += onStart;
            SceneLoader.OnOperationCompleted += onComplete;

            try
            {
                Task task = SceneLoader.LoadSceneAdditiveAsync("MissingScene_" + Guid.NewGuid().ToString("N"));
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
                Assert.AreEqual(1, started);
                Assert.AreEqual(1, completed);
                Assert.AreEqual(SceneOperation.LoadSceneAdditive, startedOperation);
                Assert.AreEqual(SceneOperation.LoadSceneAdditive, completedOperation);
                Assert.IsInstanceOf<InvalidOperationException>(completedException);
                Assert.IsFalse(SceneLoader.IsBusy);
                Assert.IsFalse(SceneLoader.IsSceneTransitionInProgress);
            }
            finally
            {
                SceneLoader.OnOperationStarted -= onStart;
                SceneLoader.OnOperationCompleted -= onComplete;
            }
        }
    }
}