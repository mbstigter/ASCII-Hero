namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class PlayerFrameDimensionsTests
{
    [TestMethod]
    public void MovementAndEquipmentArtwork_AllLayersHaveExactlyFiveColumnsAndThreeRows()
    {
        var root = Path.Combine(DiskAssetFileProvider.WwwRoot, "Assets", "Global", "Sprites", "Player");
        var files = Directory.EnumerateDirectories(root)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.txt", SearchOption.AllDirectories))
            .ToArray();
        Assert.IsNotEmpty(files);
        foreach (var file in files)
        {
            var lines = File.ReadAllText(file).Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            var rows = new List<string>();
            void AssertFrame()
            {
                Assert.HasCount(3, rows, file);
                foreach (var row in rows)
                {
                    Assert.AreEqual(5, row.Length, file);
                }
                rows.Clear();
            }

            foreach (var line in lines)
            {
                if (line.Trim() is "//end" or "//end frame")
                {
                    AssertFrame();
                }
                else
                {
                    rows.Add(line);
                }
            }
            if (rows.Count > 0)
            {
                AssertFrame();
            }
        }
    }
}
