using Verse;
using Verse.Sound;
using UniversalSqueaker.Kernel;

namespace UniversalSqueaker;

/// <summary>
/// 内核↔适配层接缝：按原生 defName 绑定游戏最终加载的 SoundDef；
/// ISoundGate核对动态资格，Verse.Rand收敛为IRollSource；
/// catalog 域包投影为 VoicePackEntry[]。域身份端到端 = AudioDomain（记录自身 raceDefName/xenotypeDefName），
/// 无内置种族特判。Race 候选按 pack 声明的 raceDefName 精确匹配域，跨 race 池隔离。
/// </summary>
internal static partial class SqueakKernelAdapter
{
    private sealed class KernelGate : ISoundGate
    {
        private readonly Pawn? pawn;
        private readonly Map? map;
        private readonly TargetInfo? target;

        public KernelGate(Pawn? pawn, Map? map, TargetInfo? target)
        {
            this.pawn = pawn;
            this.map = map;
            this.target = target;
        }

        public bool Playable(string soundKey, SelectionContext ctx)
        {
            if (soundKey == null) return false;
            SoundDef? sound = UsAudioBindings.Resolve(soundKey);
            if (sound == null || sound.sustain && !ctx.Sustained) return false;
            return (ctx.Production ? SqueakSoundAvailabilityCache.GetProductionPlayability(sound, pawn) : SqueakSoundAvailabilityCache.GetNativePlayability(sound, map, target)) == SqueakSoundPlayability.Playable;
        }
    }

    private sealed class RandRollSource : IRollSource
    {
        public double Next01() => Rand.Value;
    }

    public static ISoundGate GateFor(Pawn? pawn, Map? map, TargetInfo? target)
        => new KernelGate(pawn, map, target);

    public static IRollSource Rolls => new RandRollSource();

    public static SelectionMode ToSelectionMode(SqueakVoicePackMode mode) => mode switch
    {
        SqueakVoicePackMode.Fallback => SelectionMode.Fallback,
        SqueakVoicePackMode.Remix => SelectionMode.Remix,
        SqueakVoicePackMode.Vanilla => SelectionMode.Off,
        SqueakVoicePackMode.Disabled => SelectionMode.Disabled,
        _ => SelectionMode.Off,
    };
}
