namespace Nytherion.GamePlay.Combat
{
    public sealed class ArmorBreakEffect : StatusEffect
    {
        public override string EffectId => "ArmorBreak";
        public float DamageMultiplier { get; private set; }

        public ArmorBreakEffect(float duration, float bonus)
        {
            Duration = duration;
            DamageMultiplier = 1f + bonus;
        }

        public override void OnStack(StatusEffect newEffect)
        {
            if (!(newEffect is ArmorBreakEffect next)) return;
            ModifyDuration(next.Duration);
            DamageMultiplier = next.DamageMultiplier;
        }

        public override void OnApply() { }
        public override void OnUpdate(float deltaTime) { }
        public override void OnRemove() { }
    }
}
