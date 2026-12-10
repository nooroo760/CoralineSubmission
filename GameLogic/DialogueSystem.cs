using Coraline.Core;

namespace Coraline.GameLogic;

public sealed record DialogueLine(string Speaker, string Text, IReadOnlyList<string> Choices);

public sealed class DialogueSystem
{
    private readonly GameEventBus _eventBus;
    private readonly List<DialogueLine> _queue = [];
    private int _index = -1;

    public bool IsActive => _index >= 0 && _index < _queue.Count;

    public DialogueSnapshot? CurrentSnapshot =>
        IsActive
            ? new DialogueSnapshot(true, _queue[_index].Speaker, _queue[_index].Text, _queue[_index].Choices)
            : null;

    public DialogueSystem(GameEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public void Start(IReadOnlyList<DialogueLine> lines)
    {
        _queue.Clear();
        if (lines.Count == 0)
        {
            _index = -1;
            return;
        }

        _queue.AddRange(lines);
        _index = 0;
        var current = _queue[0];
        _eventBus.Publish(new DialogueAdvancedEvent(current.Speaker, current.Text, null));
    }

    public bool Advance(int? selectedChoiceIndex = null)
    {
        if (!IsActive) return false;

        var prev = _queue[_index];
        _index++;
        if (_index >= _queue.Count)
        {
            _queue.Clear();
            _index = -1;
            _eventBus.Publish(new DialogueAdvancedEvent(prev.Speaker, string.Empty, selectedChoiceIndex));
            return false;
        }

        var next = _queue[_index];
        _eventBus.Publish(new DialogueAdvancedEvent(next.Speaker, next.Text, selectedChoiceIndex));
        return true;
    }

    public static IReadOnlyList<DialogueLine> GetNpcScript(EntityType npcType) => npcType switch
    {
        EntityType.RealMom =>
        [
            new("Mom", "Not now, Coraline. I have a garden catalog deadline.", []),
            new("Mom", "Go explore the old house or count all the windows.", [])
        ],
        EntityType.RealDad =>
        [
            new("Dad", "Uh-huh... sure, kiddo. Ask your mother.", []),
            new("Dad", "I'm busy typing—maybe check out the drawing room.", [])
        ],
        EntityType.OtherMom =>
        [
            new("Other Mother", "Welcome home, sweet Coraline! We've been waiting for you.", []),
            new("Other Mother", "Enjoy the warm feast and your glowing garden—your bed is ready whenever you're sleepy.", [])
        ],
        EntityType.OtherDad =>
        [
            new("Other Father", "The garden is blooming just for you, kiddo!", []),
            new("Other Father", "Everything in this house was made to make you smile.", [])
        ],
        _ => []
    };

    public static IReadOnlyList<DialogueLine> GetButtonOfferScript() =>
    [
        new("Other Mother", "You may stay with us forever, Coraline... there is just one tiny thing we need to do.", []),
        new("Other Mother", "Black is traditional—let us sew shiny new buttons over your eyes!", ["Refuse: Never! I'm going home!"])
    ];

    public static string GetObjectiveHint(StoryPhase phase, bool talkedReal, bool doorLocked, int collectedEyes) => phase switch
    {
        StoryPhase.RealWorldIntro => talkedReal ? "Inspect the Small Door in the Drawing Room (E)" : "Talk to Mom or Dad, or explore the house & garden (E)",
        StoryPhase.TunnelToOther => "Crawling through the magical glittering tunnel...",
        StoryPhase.OtherWorldCozy => "Meet your Other Parents, enjoy the feast & garden, then sleep in your Bed (E)",
        StoryPhase.SleepToReal => "Falling asleep in the Other World...",
        StoryPhase.RealWorldReturn => "You woke up back in the Real World. Return to the Small Door (E).",
        StoryPhase.ButtonOffer => "The Other Mother offers buttons for your eyes... (Press E to refuse)",
        StoryPhase.NightmareHunt => doorLocked ? $"Find all 3 Ghost Eyes ({collectedEyes}/3) — avoid the monsters!" : "The Small Door unlocked! Hold E at the Small Door to escape!",
        StoryPhase.SpiderBossEscape => "Dodge Spider-Beldam's webs and hold E at the Small Door to slam it shut!",
        StoryPhase.Victory => "You escaped the Other World and slammed the Small Door shut!",
        _ => string.Empty
    };
}
