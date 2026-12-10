using OpenTK.Mathematics;

namespace Coraline.Core;

public enum StoryPhase
{
    RealWorldIntro,
    TunnelToOther,
    OtherWorldCozy,
    SleepToReal,
    RealWorldReturn,
    ButtonOffer,
    NightmareHunt,
    SpiderBossEscape,
    Victory
}

public enum WorldMood
{
    RealBoring,
    OtherCozy,
    OtherNightmare,
    SpiderWebWorld
}

public enum BossAttackKind
{
    None,
    WebShot,
    SpiderLunge
}

public sealed record DialogueSnapshot(
    bool IsActive,
    string Speaker,
    string Line,
    IReadOnlyList<string> Choices
);

public readonly record struct BossSnapshot(
    bool IsActive,
    string StateTag,
    BossAttackKind ActiveAttack,
    Vector2 TelegraphStart,
    Vector2 TelegraphEnd
);

public static class StoryModelManifest
{
    public const string Coraline = "coraline.glb";
    public const string RealMom = "real_mom.glb";
    public const string RealDad = "real_dad.glb";
    public const string OtherMom = "other_mom.glb";
    public const string OtherDad = "other_dad.glb";
    public const string OtherMomMonster = "other_mom_monster.glb";
    public const string OtherDadMonster = "other_dad_monster.glb";
    public const string Buttons = "clothes_buttons_pack_-_4_detail_levels.glb";
    public const string KeyAndStuff = "coraline_key_and_stuff.glb";
    public const string Cake = "coraline_cake.glb";
    public const string Garden = "coraline_garden.glb";

    public static IReadOnlyList<string> AllFiles { get; } =
    [
        Coraline,
        RealMom,
        RealDad,
        OtherMom,
        OtherDad,
        OtherMomMonster,
        OtherDadMonster,
        Buttons,
        KeyAndStuff,
        Cake,
        Garden
    ];
}
