using UnityEngine;

namespace SteamEngineer
{
    /// <summary>Phases shared by enemies with a telegraphed attack.</summary>
    public enum EnemyAttackPhase
    {
        Waiting,
        Telegraph,
        Attack,
        Return
    }

    /// <summary>
    /// Runs the common wait → telegraph → attack → return cycle while leaving
    /// movement, aiming, and attack effects to the concrete enemy behaviour.
    /// </summary>
    public sealed class EnemyAttackCycle
    {
        public EnemyAttackPhase Phase { get; private set; } = EnemyAttackPhase.Waiting;
        public event System.Action<EnemyAttackPhase, EnemyAttackPhase> PhaseChanged;

        float cooldownRemaining;
        float telegraphRemaining;

        public void Reset(float initialCooldown)
        {
            SetPhase(EnemyAttackPhase.Waiting);
            cooldownRemaining = Mathf.Max(0f, initialCooldown);
            telegraphRemaining = 0f;
        }

        public void Tick(float deltaTime, float telegraphDuration, float cooldown,
            IEnemyAttackCycleBehaviour behaviour)
        {
            if (behaviour == null) return;
            deltaTime = Mathf.Max(0f, deltaTime);

            switch (Phase)
            {
                case EnemyAttackPhase.Waiting:
                    behaviour.UpdateWaiting(deltaTime);
                    cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);
                    if (cooldownRemaining <= 0f && behaviour.ShouldBeginAttack)
                    {
                        SetPhase(EnemyAttackPhase.Telegraph);
                        telegraphRemaining = Mathf.Max(0f, telegraphDuration);
                        behaviour.BeginTelegraph();
                        if (telegraphRemaining <= 0f) BeginAttack(behaviour);
                    }
                    break;

                case EnemyAttackPhase.Telegraph:
                    behaviour.UpdateTelegraph(deltaTime);
                    telegraphRemaining = Mathf.Max(0f, telegraphRemaining - deltaTime);
                    if (telegraphRemaining <= 0f) BeginAttack(behaviour);
                    break;

                case EnemyAttackPhase.Attack:
                    if (behaviour.UpdateAttack(deltaTime))
                    {
                        SetPhase(EnemyAttackPhase.Return);
                        behaviour.BeginReturn();
                    }
                    break;

                case EnemyAttackPhase.Return:
                    if (behaviour.UpdateReturn(deltaTime))
                    {
                        SetPhase(EnemyAttackPhase.Waiting);
                        cooldownRemaining = Mathf.Max(0f, cooldown);
                    }
                    break;
            }
        }

        public void ForceReturn(IEnemyAttackCycleBehaviour behaviour)
        {
            if (behaviour == null || Phase == EnemyAttackPhase.Return) return;
            SetPhase(EnemyAttackPhase.Return);
            telegraphRemaining = 0f;
            behaviour.BeginReturn();
        }

        void BeginAttack(IEnemyAttackCycleBehaviour behaviour)
        {
            SetPhase(EnemyAttackPhase.Attack);
            behaviour.BeginAttack();
        }

        void SetPhase(EnemyAttackPhase next)
        {
            if (Phase == next) return;
            var previous = Phase;
            Phase = next;
            PhaseChanged?.Invoke(previous, next);
        }
    }

    /// <summary>Attack-specific actions called by EnemyAttackCycle.</summary>
    public interface IEnemyAttackCycleBehaviour
    {
        bool ShouldBeginAttack { get; }
        void UpdateWaiting(float deltaTime);
        void BeginTelegraph();
        void UpdateTelegraph(float deltaTime);
        void BeginAttack();
        bool UpdateAttack(float deltaTime);
        void BeginReturn();
        bool UpdateReturn(float deltaTime);
    }
}
