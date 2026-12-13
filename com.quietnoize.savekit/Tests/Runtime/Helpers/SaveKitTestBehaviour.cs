namespace QuietNoize.SaveKit.Tests
{
    using QuietNoize.SaveKit;
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    internal enum TestMood
    {
        Calm,
        Angry,
        Sleepy
    }

    [Serializable]
    internal struct TestInventory
    {
        public int Gold;
        public string[] Tags;
        public Vector3 Anchor;
    }

    /// <summary>
    /// Custom metadata that a game attaches to a save (slot title, playtime, ...).
    /// </summary>
    [Serializable]
    internal class TestSaveMetadata
    {
        public string Title;
        public int PlaytimeSeconds;
    }

    [Serializable]
    internal class TestQuest
    {
        public string Title;
        public int Progress;
        public List<string> Notes = new List<string>();
    }

#pragma warning disable CS0414, CS0649
    /// <summary>
    /// A component with every kind of member SaveKit has to deal with.
    /// </summary>
    internal class SaveKitTestBehaviour : MonoBehaviour, IPreLoadHandler, IPostLoadHandler
    {
        // Plain values
        public int Health = 100;
        public float Speed = 1.5f;
        public string Label = "start";
        public bool IsAlert;
        public Vector3 Target = Vector3.zero;
        public TestMood Mood = TestMood.Calm;
        public int? Bonus;

        // Nested / composite values
        public TestInventory Inventory;
        public TestQuest Quest;

        // Collections & Dictionaries
        public List<int> Numbers = new List<int>();
        public int[] Scores = new int[0];
        public Dictionary<string, int> Stats = new Dictionary<string, int>();

        // Private but marked with SaveableMember
        [SaveableMember] private int m_saveableSecret = 7;
        [SaveableMember] private Dictionary<string, int> m_saveableDict = new Dictionary<string, int>();

        // Private but serialized by Unity
        [SerializeField] private string m_secret = "hidden";

        // Things SaveKit must NOT offer for saving
        [NonSerialized] public int Transient;
        public readonly int ReadOnlyField = 5;
        public const int Constant = 1;
        public static int StaticField;
        private int m_notSerialized = 3;
        public Dictionary<string, Action> UnsupportedDict;

        // Properties
        public int PropertyValue { get; set; }
        public int ReadOnlyProperty => 3;
        public string Secret
        {
            get => m_secret;
            set => m_secret = value;
        }
        public int SaveableSecret
        {
            get => m_saveableSecret;
            set => m_saveableSecret = value;
        }
        public Dictionary<string, int> SaveableDict
        {
            get => m_saveableDict;
            set => m_saveableDict = value;
        }

        // Load-hook bookkeeping
        public int PreLoadCalls;
        public int PostLoadCalls;
        public int HealthAtPreLoad;
        public int HealthAtPostLoad;

        public void OnPreLoad()
        {
            PreLoadCalls++;
            HealthAtPreLoad = Health;
        }

        public void OnPostLoad()
        {
            PostLoadCalls++;
            HealthAtPostLoad = Health;
        }
    }
#pragma warning restore CS0414, CS0649
}
