using Combat;

namespace Models.Interfaces
{
    public interface ICombatant
    {
        Fighter Fighter { get; }
        bool IsDead { get; }
        bool IsAttacking { get; set; }
        float CurrentHealth { get; }
        float MaxHealth { get; }
        float Damage { get; }
        float TimeBetweenAttack { get; }
        void ReleaseDefeatedView();
    }
}
