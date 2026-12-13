namespace Yarchess.Core.Match;

/// <summary>A time control offered to the player. <see cref="BaseSec"/> = 0 means no clock.</summary>
public sealed record TimeControl(string Id, string Label, string Short, int BaseSec, int IncSec)
{
    public static readonly TimeControl Bullet = new("bullet", "Пуля", "1+0", 60, 0);
    public static readonly TimeControl Blitz = new("blitz", "Блиц", "3+2", 180, 2);
    public static readonly TimeControl Rapid = new("rapid", "Рапид", "10+5", 600, 5);
    public static readonly TimeControl Unlimited = new("unlimited", "Без времени", "∞", 0, 0);
    public static readonly IReadOnlyList<TimeControl> All = [Bullet, Blitz, Rapid, Unlimited];

    public bool Timed => BaseSec > 0;
    public long BaseMs => BaseSec * 1000L;
    public long IncMs => IncSec * 1000L;
    public string PgnTag => !Timed ? "-" : IncSec > 0 ? $"{BaseSec}+{IncSec}" : $"{BaseSec}";

    public static TimeControl Get(string? id) => All.FirstOrDefault(t => t.Id == id) ?? Blitz;
}
