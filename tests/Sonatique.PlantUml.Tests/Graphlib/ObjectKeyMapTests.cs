using System.Globalization;
using Sonatique.PlantUml.Graphlib;

namespace Sonatique.PlantUml.Tests.Graphlib;

/// <summary>
///     Unit tests of <see cref="ObjectKeyMap{TValue}"/>: the key order of a JavaScript object.
/// </summary>
public class ObjectKeyMapTests
{
    /// <summary>
    ///     Validates that array-index keys come first in numeric order, then the other keys in insertion order.
    /// </summary>
    [Fact]
    public void ObjectKeyMap_Keys_MixedKeys_IndexesFirstThenInsertionOrder()
    {
        // Arrange
        var map = new ObjectKeyMap<int>();
        foreach (var key in new[] { "b", "10", "a", "2", "07", "-1", "1.5", "4294967295", "4294967294", "0" })
        {
            map[key] = map.Count;
        }

        // Act
        var keys = map.Keys();

        // Assert
        Assert.Equal(["0", "2", "10", "4294967294", "b", "a", "07", "-1", "1.5", "4294967295"], keys);
        Assert.Equal([9, 3, 1, 8, 0, 2, 4, 5, 6, 7], map.Values());
    }

    /// <summary>
    ///     Validates that a removed key that is added again moves to the end, and that setting an existing key keeps its
    ///     place.
    /// </summary>
    [Fact]
    public void ObjectKeyMap_Remove_KeyAddedAgain_MovesToEnd()
    {
        // Arrange
        var map = new ObjectKeyMap<string>();
        map["x"] = "1";
        map["y"] = "2";
        map["z"] = "3";

        // Act
        Assert.True(map.Remove("x"));
        Assert.False(map.Remove("missing"));
        map["x"] = "4";
        map["y"] = "5";

        // Assert
        Assert.Equal(["y", "z", "x"], map.Keys());
        Assert.Equal(["5", "3", "4"], map.Values());
        Assert.True(map.TryGetValue("x", out var value) && value == "4");
        Assert.False(map.ContainsKey("w"));
    }

    /// <summary>
    ///     Validates the keys, the values and the lookup after each of many random changes, against a plain list. Small maps
    ///     are searched and large ones are not, and the room of removed keys is used again, so the number of keys goes up and
    ///     down across these limits.
    /// </summary>
    /// <param name="keys">The number of different keys; every third one is an array index.</param>
    [Theory]
    [InlineData(3)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(17)]
    [InlineData(60)]
    public void ObjectKeyMap_RandomChanges_KeepTheOrderOfJavaScript(int keys)
    {
        // Arrange
        var random = new Random(keys);
        var pool = Enumerable.Range(0, keys).Select(i => i % 3 == 0 ? $"{(keys - i) * 7}" : $"k{i}").ToList();
        var map = new ObjectKeyMap<int>();
        var expected = new List<(string Key, int Value)>();
        for (var step = 0; step < 3_000; step++)
        {
            var key = pool[random.Next(keys)];
            var place = expected.FindIndex(e => e.Key == key);

            // Act: for some time more keys are added than removed, then the other way round
            if (random.Next(10) < (step / 300 % 2 == 0 ? 3 : 7))
            {
                Assert.Equal(place >= 0, map.Remove(key));
                expected.RemoveAll(e => e.Key == key);
            }
            else
            {
                map[key] = step;
                if (place >= 0)
                {
                    expected[place] = (key, step);
                }
                else
                {
                    expected.Add((key, step));
                }
            }

            // Assert
            var ordered = expected.OrderBy(e => e.Key[0] == 'k' ? int.MaxValue : int.Parse(e.Key, CultureInfo.InvariantCulture)).ToList();
            Assert.Equal(ordered.Count, map.Count);
            Assert.Equal(ordered.Select(e => e.Key), map.Keys());
            Assert.Equal(ordered.Select(e => e.Value), map.Values());
            Assert.All(ordered, e => Assert.Equal(e.Value, map[e.Key]));
            Assert.Equal(ordered.Count, pool.Count(map.ContainsKey));
        }
    }

    /// <summary>
    ///     Validates that null is not taken for the key of a removed entry, in a small and in a large map.
    /// </summary>
    /// <param name="keys">The number of keys.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(20)]
    public void ObjectKeyMap_NullKey_AfterRemove_Throws(int keys)
    {
        // Arrange
        var map = new ObjectKeyMap<int>();
        for (var i = 0; i < keys; i++)
        {
            map[$"k{i}"] = i;
        }

        map.Remove("k0");

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => map[null!]);
        Assert.Throws<ArgumentNullException>(() => map[null!] = 1);
        Assert.Throws<ArgumentNullException>(() => map.ContainsKey(null!));
        Assert.Throws<ArgumentNullException>(() => map.TryGetValue(null!, out _));
        Assert.Throws<ArgumentNullException>(() => map.Remove(null!));
        Assert.Equal(keys - 1, map.Count);
    }

    /// <summary>
    ///     Validates that the room of removed keys is used again, so that a map does not grow while keys come and go.
    /// </summary>
    [Fact]
    public void ObjectKeyMap_KeysComeAndGo_TakesNoMoreMemory()
    {
        // Arrange
        var map = new ObjectKeyMap<int>();
        string[] keys = ["a", "b", "c", "d"];
        var before = GC.GetAllocatedBytesForCurrentThread();

        // Act
        for (var i = 0; i < 100_000; i++)
        {
            map[keys[i % 4]] = i;
            map.Remove(keys[(i + 1) % 4]);
        }

        // Assert
        // (a map that grows takes some megabytes; a collection that another test starts counts a piece of 8 KB as taken)
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 100_000);
        Assert.Equal(3, map.Count);
    }

    /// <summary>
    ///     Validates that a missing key has no value to get.
    /// </summary>
    [Fact]
    public void ObjectKeyMap_MissingKey_Throws()
    {
        // Act / Assert
        Assert.Throws<KeyNotFoundException>(() => new ObjectKeyMap<int>()["a"]);
    }

    /// <summary>
    ///     Validates that a map of two keys takes little memory: a graph has several maps for each box, most of them with
    ///     one or two keys.
    /// </summary>
    [Fact]
    public void ObjectKeyMap_TwoKeys_TakeLittleMemory()
    {
        // Arrange
        var before = GC.GetAllocatedBytesForCurrentThread();

        // Act
        for (var i = 0; i < 1_000; i++)
        {
            var map = new ObjectKeyMap<int>();
            map["a"] = 1;
            map["b"] = 2;
        }

        // Assert
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 200_000);
    }

    /// <summary>
    ///     Validates the array-index rule on its edge cases.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="expected">Whether it is an array index.</param>
    [Theory]
    [InlineData("0", true)]
    [InlineData("42", true)]
    [InlineData("4294967294", true)]
    [InlineData("4294967295", false)]
    [InlineData("00", false)]
    [InlineData("01", false)]
    [InlineData("", false)]
    [InlineData("1e3", false)]
    [InlineData("+1", false)]
    [InlineData("12345678901", false)]
    public void ObjectKeyMap_IsArrayIndex_Key_MatchesJavaScript(string key, bool expected)
    {
        // Act
        var actual = ObjectKeyMap<int>.IsArrayIndex(key, out _);

        // Assert
        Assert.Equal(expected, actual);
    }
}
