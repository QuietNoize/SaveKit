namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using System;
    using System.Collections;
    using System.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;

    internal sealed class SaveManagerSceneStateTests : SaveKitPlayModeTestBase
    {
        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
        }

        [UnityTest]
        public IEnumerator SaveAndLoadActiveSceneStatesAsync_RestoresComponentState()
        {
            GameObjectSaveHandler handler = SaveKitTestUtil.CreateSaveObject(
                "ActiveSceneHero",
                0,
                out SaveKitTestBehaviour behaviour,
                null,
                new[] { "Health", "Label" }
            );
            Track(handler.gameObject);

            behaviour.Health = 250;
            behaviour.Label = "SavedState";

            Task saveTask = SaveManager.SaveActiveSceneStatesAsync();
            yield return new WaitUntil(() => saveTask.IsCompleted);
            Assert.IsFalse(saveTask.IsFaulted, saveTask.Exception?.ToString());

            behaviour.Health = 12;
            behaviour.Label = "MutatedState";

            Task loadTask = SaveManager.LoadActiveSceneStatesAsync();
            yield return new WaitUntil(() => loadTask.IsCompleted);
            Assert.IsFalse(loadTask.IsFaulted, loadTask.Exception?.ToString());

            Assert.AreEqual(250, behaviour.Health);
            Assert.AreEqual("SavedState", behaviour.Label);
            Assert.IsFalse(SaveManager.IsBusy);
        }

        [UnityTest]
        public IEnumerator SaveAndLoadSceneStateAsync_ByActiveSceneName_RestoresComponentState()
        {
            GameObjectSaveHandler handler = SaveKitTestUtil.CreateSaveObject(
                "NamedSceneHero",
                0,
                out SaveKitTestBehaviour behaviour,
                null,
                new[] { "Health", "Label" }
            );
            Track(handler.gameObject);

            behaviour.Health = 75;
            behaviour.Label = "Checkpoint";

            string sceneName = SceneManager.GetActiveScene().name;

            Task saveTask = SaveManager.SaveSceneStateAsync(sceneName);
            yield return new WaitUntil(() => saveTask.IsCompleted);
            Assert.IsFalse(saveTask.IsFaulted, saveTask.Exception?.ToString());

            behaviour.Health = 1;
            behaviour.Label = "Changed";

            Task loadTask = SaveManager.LoadSceneStateAsync(sceneName);
            yield return new WaitUntil(() => loadTask.IsCompleted);
            Assert.IsFalse(loadTask.IsFaulted, loadTask.Exception?.ToString());

            Assert.AreEqual(75, behaviour.Health);
            Assert.AreEqual("Checkpoint", behaviour.Label);
            Assert.IsFalse(SaveManager.IsBusy);
        }

        [UnityTest]
        public IEnumerator LoadSceneStateAsync_UnloadedScene_FaultsAndClearsBusy()
        {
            LogAssert.ignoreFailingMessages = true;

            Task task = SaveManager.LoadSceneStateAsync("UnloadedScene_" + Guid.NewGuid().ToString("N"));
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
            Assert.IsFalse(SaveManager.IsBusy);
        }
    }
}
