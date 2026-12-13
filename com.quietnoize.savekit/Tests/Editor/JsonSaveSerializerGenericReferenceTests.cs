namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    internal interface IGenericRefMarker { }

    [Serializable]
    internal sealed class GenericRefBox<T> : IGenericRefMarker
    {
        public T Value;
    }

    [Serializable]
    internal sealed class GenericRefPair<TKey, TValue> : IGenericRefMarker
    {
        public TKey Key;
        public TValue Value;
    }

    [Serializable]
    internal sealed class GenericRefHolder
    {
        [SerializeReference] public IGenericRefMarker First;
        [SerializeReference] public IGenericRefMarker Second;
    }

    internal sealed class JsonSaveSerializerGenericReferenceTests
    {
        private static GenericRefHolder RoundTrip(GenericRefHolder holder)
        {
            string json = JsonSaveSerializer.ToJson(holder, false);
            return JsonSaveSerializer.FromJson<GenericRefHolder>(json);
        }

        [Test]
        public void ToJson_GenericReference_WritesTypeArgumentsIntoClass()
        {
            var holder = new GenericRefHolder { First = new GenericRefBox<int> { Value = 5 } };

            string json = JsonSaveSerializer.ToJson(holder, false);

            StringAssert.Contains("GenericRefBox`1[[System.Int32]]", json);
            StringAssert.DoesNotContain("Version=", json);
        }

        [Test]
        public void RoundTrip_SameGenericDefinitionWithDifferentArguments_KeepsEachType()
        {
            var holder = new GenericRefHolder
            {
                First = new GenericRefBox<int> { Value = 5 },
                Second = new GenericRefBox<string> { Value = "hello" }
            };

            GenericRefHolder restored = RoundTrip(holder);

            Assert.IsInstanceOf<GenericRefBox<int>>(restored.First);
            Assert.IsInstanceOf<GenericRefBox<string>>(restored.Second);
            Assert.AreEqual(5, ((GenericRefBox<int>)restored.First).Value);
            Assert.AreEqual("hello", ((GenericRefBox<string>)restored.Second).Value);
        }

        [Test]
        public void RoundTrip_NestedGenericArguments_KeepsConcreteTypes()
        {
            var holder = new GenericRefHolder
            {
                First = new GenericRefPair<string, GenericRefBox<int>>
                {
                    Key = "k",
                    Value = new GenericRefBox<int> { Value = 7 }
                },
                Second = new GenericRefBox<List<int>> { Value = new List<int> { 1, 2, 3 } }
            };

            GenericRefHolder restored = RoundTrip(holder);

            var pair = (GenericRefPair<string, GenericRefBox<int>>)restored.First;
            Assert.AreEqual("k", pair.Key);
            Assert.AreEqual(7, pair.Value.Value);

            var list = (GenericRefBox<List<int>>)restored.Second;
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, list.Value);
        }

        [Test]
        public void FromJson_ReferenceSavedWithoutGenericArguments_ThrowsTypeLoadException()
        {
            // Saves written before generic arguments were recorded name the open definition
            // ("GenericRefBox`1"), which cannot be instantiated and must fail loudly.
            var holder = new GenericRefHolder { First = new GenericRefBox<int> { Value = 5 } };
            string json = JsonSaveSerializer.ToJson(holder, false)
                .Replace("[[System.Int32]]", string.Empty);

            Assert.Throws<TypeLoadException>(() => JsonSaveSerializer.FromJson<GenericRefHolder>(json));
        }
    }
}
