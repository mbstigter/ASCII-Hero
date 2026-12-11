using ASCII_Hero.Client.Game.Assets;
using ASCII_Hero.Client.Game.Physics;
using ASCII_Hero.Client.Game.World;

namespace ASCII_Hero.Tests.Assets;

[TestClass]
public sealed class PlayerArtworkConventionTests
{
    private const string Folder = "Assets/Global/Sprites/Hero";
    private static readonly Dictionary<string, string> ArtworkFolders = new() { ["airpack"] = "AirPack" };

    private sealed class Provider : IAssetFileProvider
    {
        public Dictionary<string, string> Files { get; } = [with(StringComparer.Ordinal)];
        public List<string> Requests { get; } = [];

        public Task<string?> TryReadTextAsync(string relativePath)
        {
            Requests.Add(relativePath);
            return Task.FromResult(Files.GetValueOrDefault(relativePath));
        }
    }

    private static Provider StandardPlayer(string settings = "")
    {
        var provider = new Provider();
        provider.Files[$"{Folder}/Hero_settings.ini"] = settings;
        foreach (var pose in Player2D.RequiredPoses)
        {
            var facings = pose == "Climb" ? new[] { "idle", "up", "down" }
                : pose == "Swim" ? ["idle", "left", "right", "up", "down"]
                : ["idle", "left", "right"];
            foreach (var facing in facings)
            {
                provider.Files[$"{Folder}/{pose}/Hero_{pose.ToLowerInvariant()}_{facing}_characters.txt"] = "N";
            }
        }
        return provider;
    }

    private static Task<SpriteAsset> LoadPlayer(Provider provider) =>
        new SpriteLoader(provider).LoadPlayerAsync("Hero", [], worldName: null, playerArtworkFolders: ArtworkFolders);

    [TestMethod]
    public async Task ExplicitPlayerEntryPoint_DiscoversRequiredPosesWithoutChangingOtherSprites()
    {
        var provider = StandardPlayer();
        var sprite = await LoadPlayer(provider);
        Assert.AreEqual("Walk", sprite.DefaultPose);
        Assert.HasCount(7, sprite.Poses!);
        Assert.HasCount(23, sprite.Clips);
        Assert.DoesNotContain("Shimmy", sprite.Poses!.Keys);
        Assert.AreEqual("swim_down", sprite.GetClipName("Swim", Facing.Down));
        new Player2D().Spawn(sprite);

        var generic = await new SpriteLoader(provider).LoadAsync("Hero", [], worldName: null);
        Assert.IsNull(generic.Poses);
        Assert.IsEmpty(generic.Clips);
    }

    [TestMethod]
    public async Task OptionalArtwork_UsesExactFacingAndNormalFallbackWithoutRuntimeReads()
    {
        var provider = StandardPlayer("[Animation]\nFrameDurationSeconds = 1.5\nMode = PingPong\nDefaultFrame = 1\n[Sounds]\nWalk = Step");
        provider.Files[$"{Folder}/AirPack/Hero_airpack_walk_idle_characters.txt"] = "A";
        provider.Files[$"{Folder}/AirPack/Hero_airpack_jump_right_characters.txt"] = "R";
        var sprite = await LoadPlayer(provider);
        Assert.AreEqual("airpack_walk_idle", sprite.GetPlayerClipName("Walk", Facing.Idle, "airpack"));
        Assert.AreEqual("walk_left", sprite.GetPlayerClipName("Walk", Facing.Left, "airpack"));
        Assert.AreEqual("walk_right", sprite.GetPlayerClipName("Walk", Facing.Right, "airpack"));
        Assert.AreEqual("jump_left", sprite.GetPlayerClipName("Jump", Facing.Left, "airpack"));
        Assert.AreEqual("climb_up", sprite.GetPlayerClipName("Climb", Facing.Up, "airpack"));
        Assert.AreEqual("jump_idle", sprite.GetPlayerClipName("Jump", Facing.Idle, "missing"));
        Assert.AreEqual(1.5, sprite.GetClip("airpack_walk_idle").FrameDurationSeconds);
        Assert.AreEqual(AnimationMode.PingPong, sprite.GetClip("airpack_walk_idle").AnimationMode);

        var item = new Collectable2D();
        item.Spawn(new SpriteAsset
        {
            Name = "Wearable", EmptyChar = ' ', Clips = sprite.Clips,
            Equipment = EquipmentDefinition.Parse(IniDocument.Parse(
                "[Equipment]\nAllowedMovement = Walk, Jump\nInactiveClip = inactive\nPlayerArtwork = airpack\nDrawInFront = Walk"), "Wearable"),
        }, "walk_idle", 0, Vector2D.Zero);
        var player = new Player2D();
        player.Spawn(sprite);
        var gear = new Gear2D("CustomSlot", "?");
        player.Gear.Add(gear);
        gear.Add(item);
        player.AddContact(ContactType.SurfaceBottom, new StaticObject2D());
        var reads = provider.Requests.Count;
        player.UpdatePose();
        Assert.AreEqual("Walk", player.ResolvedPose);
        Assert.AreEqual("airpack_walk_idle", player.Clip.Name);
        Assert.AreSame(sprite.GetClip("airpack_walk_idle").Frames[0], player.Frame);
        Assert.AreEqual("Step", sprite.PoseSounds[player.ResolvedPose]);
        player.MoveIntentX = -1;
        player.UpdatePose();
        Assert.AreEqual("walk_left", player.Clip.Name);
        player.RemoveContact(ContactType.SurfaceBottom);
        player.MoveIntentX = 1;
        player.UpdatePose();
        Assert.AreEqual("Jump", player.ResolvedPose);
        Assert.AreEqual("airpack_jump_right", player.Clip.Name);
        Assert.HasCount(reads, provider.Requests);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MissingRequiredArtwork_ThrowsEvenWhenGearHasMatchingArtwork(bool tinted)
    {
        var provider = StandardPlayer(tinted ? "[Animation.jump_right]\nTintColor = L" : "");
        provider.Files.Remove($"{Folder}/Jump/Hero_jump_right_characters.txt");
        provider.Files[$"{Folder}/AirPack/Hero_airpack_jump_right_characters.txt"] = "R";
        var error = await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => LoadPlayer(provider));
        Assert.Contains("jump_right", error.Message);
    }

    [TestMethod]
    [DataRow("R", "x")]
    [DataRow("R", "1\n//end\n1")]
    [DataRow("", null)]
    public async Task ExistingMalformedOverride_ThrowsInsteadOfFallingBack(string characters, string? light)
    {
        var provider = StandardPlayer();
        provider.Files[$"{Folder}/AirPack/Hero_airpack_jump_right_characters.txt"] = characters;
        if (light is not null)
        {
            provider.Files[$"{Folder}/AirPack/Hero_airpack_jump_right_light.txt"] = light;
        }
        await Assert.ThrowsExactlyAsync<FormatException>(() => LoadPlayer(provider));
    }

    [TestMethod]
    public async Task OptionalShimmy_IsDiscoveredAndPartialStandardArtworkFailsLoudly()
    {
        var provider = StandardPlayer();
        foreach (var facing in new[] { "idle", "up", "down" })
        {
            provider.Files[$"{Folder}/Climb/Hero_climb_shimmy_{facing}_characters.txt"] = "S";
        }
        provider.Files[$"{Folder}/AirPack/Hero_airpack_climb_shimmy_up_characters.txt"] = "A";
        var sprite = await LoadPlayer(provider);
        Assert.AreEqual("climb_shimmy_down", sprite.GetClipName("Shimmy", Facing.Down));
        Assert.AreEqual("airpack_climb_shimmy_up", sprite.GetPlayerClipName("Shimmy", Facing.Up, "airpack"));
        provider.Files.Remove($"{Folder}/Climb/Hero_climb_shimmy_idle_characters.txt");
        await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => LoadPlayer(provider));
    }

    [TestMethod]
    public async Task ExplicitPosesAndFolders_RetainCustomExceptionsAndLegacyEquipmentAliases()
    {
        var provider = new Provider();
        provider.Files[$"{Folder}/Hero_settings.ini"] = "[Poses]\nDefault = Walk\n"
            + string.Join('\n', Player2D.RequiredPoses.Select(pose => $"{pose} = normal_idle"))
            + "\nCustom = custom_idle\n[ClipFolders]\nnormal = Authored\ncustom_idle = Special";
        provider.Files[$"{Folder}/Authored/Hero_normal_idle_characters.txt"] = "N";
        provider.Files[$"{Folder}/Special/Hero_custom_idle_characters.txt"] = "C";
        var sprite = await new SpriteLoader(provider).LoadPlayerAsync("Hero", [], null);
        Assert.AreEqual("normal_idle", sprite.GetClipName("Walk", Facing.Left));
        Assert.AreEqual('C', sprite.GetClip("custom_idle").Frames[0].Chars[0, 0]);
        var equipment = EquipmentDefinition.Parse(IniDocument.Parse(
            "[Equipment]\nAllowedMovement = Walk\nInactiveClip = inactive\nDrawInFront = Jump\n[Equipment.Poses]\nJump = Custom"), "Wearable")!;
        var item = new Collectable2D();
        item.Spawn(new SpriteAsset { Name = "Wearable", EmptyChar = ' ', Clips = sprite.Clips, Equipment = equipment },
            "normal_idle", 0, Vector2D.Zero);
        var player = new Player2D();
        player.Spawn(sprite);
        var gear = new Gear2D("CustomSlot", "?");
        player.Gear.Add(gear);
        gear.Add(item);
        player.UpdatePose();
        Assert.AreEqual("Custom", player.ResolvedPose);
        Assert.AreEqual("custom_idle", player.Clip.Name);
        Assert.IsTrue(equipment.IsDrawnInFront(player.ResolvedPose));

        provider.Files[$"{Folder}/Hero_settings.ini"] = "[Poses]\nDefault = Walk\nWalk = normal_idle\n[ClipFolders]\nnormal = Authored";
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => LoadPlayer(provider));
    }

    [TestMethod]
    public async Task ExplicitPlayerPoses_PreserveFlatLayoutForStandardClipNames()
    {
        var provider = new Provider();
        provider.Files[$"{Folder}/Hero_settings.ini"] = "[Poses]\nDefault = Walk\n"
            + string.Join('\n', Player2D.RequiredPoses.Select(pose => $"{pose} = walk_idle"));
        provider.Files[$"{Folder}/Hero_walk_idle_characters.txt"] = "N";
        var sprite = await LoadPlayer(provider);
        Assert.AreEqual("walk_idle", sprite.GetClipName("Walk", Facing.Left));
        Assert.AreEqual('N', sprite.GetClip("walk_idle").Frames[0].Chars[0, 0]);
    }

    [TestMethod]
    public async Task ArtworkAnimation_RetainsPerClipSettingsAndDoesNotRestartUnchangedClip()
    {
        var provider = StandardPlayer("[Animation]\nFrameDurationSeconds = 1.5\nMode = PingPong\nDefaultFrame = 1\n"
            + "[Animation.walk_left]\nCellsPerFrame = 2.4\nMode = Loop\nDefaultFrame = 0\n"
            + "[Animation.airpack_jump_right]\nFrameDurationSeconds = 0.2\nMode = Once\nDefaultFrame = 2\nReverse = true");
        provider.Files[$"{Folder}/AirPack/Hero_airpack_jump_right_characters.txt"] = "A\n//end\nB\n//end\nC";
        var sprite = await LoadPlayer(provider);
        var normal = sprite.GetClip(sprite.GetPlayerClipName("Walk", Facing.Left, "airpack"));
        Assert.AreEqual(2.4, normal.CellsPerFrame);
        Assert.AreEqual(AnimationMode.Loop, normal.AnimationMode);
        Assert.AreEqual(0, normal.DefaultFrame);
        var player = new Player2D();
        player.Spawn(sprite);
        var item = new Collectable2D();
        item.Spawn(new SpriteAsset
        {
            Name = "Wearable", EmptyChar = ' ', Clips = sprite.Clips,
            Equipment = EquipmentDefinition.Parse(IniDocument.Parse(
                "[Equipment]\nAllowedMovement = Walk\nInactiveClip = inactive\nPlayerArtwork = airpack"), "Wearable"),
        }, "walk_idle", 0, Vector2D.Zero);
        var gear = new Gear2D("CustomSlot", "?");
        player.Gear.Add(gear);
        gear.Add(item);
        player.MoveIntentX = 1;
        player.UpdatePose();
        Assert.AreEqual("Jump", player.ResolvedPose);
        Assert.AreEqual(0.2, player.Clip.FrameDurationSeconds);
        Assert.IsTrue(player.Clip.Reverse);
        Assert.AreEqual('C', player.Frame.Chars[0, 0]);
        Assert.IsTrue(player.AdvanceAnimation(0.2));
        Assert.AreEqual('B', player.Frame.Chars[0, 0]);
        player.UpdatePose();
        Assert.AreEqual('B', player.Frame.Chars[0, 0]);
        Assert.IsTrue(player.AdvanceAnimation(0.2));
        Assert.AreEqual('A', player.Frame.Chars[0, 0]);
    }

    [TestMethod]
    public async Task ArtworkFolder_UsesExplicitOverridesAndSupportsUnderscoredFamilies()
    {
        var provider = StandardPlayer("[ClipFolders]\nairpack_jump_left = Special");
        provider.Files[$"{Folder}/Special/Hero_airpack_jump_left_characters.txt"] = "L";
        provider.Files[$"{Folder}/AirPack/Hero_air_pack_jump_right_characters.txt"] = "R";
        var sprite = await new SpriteLoader(provider).LoadPlayerAsync("Hero", [], null,
            new Dictionary<string, string> { ["airpack"] = "AirPack", ["air_pack"] = "AirPack" });
        Assert.AreEqual('L', sprite.GetClip(sprite.GetPlayerClipName("Jump", Facing.Left, "airpack")).Frames[0].Chars[0, 0]);
        Assert.AreEqual('R', sprite.GetClip(sprite.GetPlayerClipName("Jump", Facing.Right, "air_pack")).Frames[0].Chars[0, 0]);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("../Other")]
    [DataRow("bad family")]
    public void MalformedArtworkFamily_IsRejected(string family)
    {
        Assert.ThrowsExactly<FormatException>(() => EquipmentDefinition.Parse(IniDocument.Parse(
            $"[Equipment]\nAllowedMovement = Walk\nInactiveClip = inactive\nPlayerArtwork = {family}"), "Wearable"));
    }
}
