using System.IO;
using NUnit.Framework;
using SecondCatch.UI;
using UnityEditor;
using UnityEngine;

namespace SecondCatch.Tests
{
    public sealed class UiSpriteImportTests
    {
        [Test]
        public void EachUiTextureLoadsAsASpriteByItsResourceKey()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Art/UI/Resources" });
            Assert.IsNotEmpty(guids);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var expected = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(expected, path);
                Assert.AreEqual(expected, UiSprites.Get(Path.GetFileNameWithoutExtension(path)), path);
            }
        }
    }
}
