using UnityEngine;

namespace SteamEngineer
{
    // Aerial enemy that uses the shared wait/telegraph/attack/return cycle.
    public class EnemyDiver : EnemyBase, IEnemyAttackCycleBehaviour
    {
        public float hoverAmp = 0.5f, hoverFreq = 2f, detectRange = 7f, diveSpeed = 9f, windup = 0.5f, returnSpeed = 3f, cooldown = 2f;

        readonly EnemyAttackCycle attackCycle = new EnemyAttackCycle();
        Vector3 home, target;
        float t;

        public EnemyAttackPhase CurrentAttackPhase => attackCycle.Phase;
        public event System.Action<EnemyAttackPhase, EnemyAttackPhase> AttackPhaseChanged
        {
            add => attackCycle.PhaseChanged += value;
            remove => attackCycle.PhaseChanged -= value;
        }
        public bool ShouldBeginAttack => player && Vector2.Distance(player.position, transform.position) < detectRange;

        protected override void Start()
        {
            base.Start();
            home = transform.position;
            t = Random.value * 6f;
            attackCycle.Reset(1f);
        }

        void Update()
        {
            if (Stunned) return;
            t += Time.deltaTime;
            attackCycle.Tick(Time.deltaTime, windup, cooldown, this);
        }

        public void UpdateWaiting(float deltaTime)
        {
            transform.position = home + Vector3.up * Mathf.Sin(t * hoverFreq) * hoverAmp;
        }

        public void BeginTelegraph() { }

        public void UpdateTelegraph(float deltaTime)
        {
            transform.position += (Vector3)(Random.insideUnitCircle * 0.03f);
        }

        public void BeginAttack()
        {
            target = player ? player.position : transform.position;
        }

        public bool UpdateAttack(float deltaTime)
        {
            transform.position = Vector3.MoveTowards(transform.position, target, diveSpeed * deltaTime);
            return (transform.position - target).sqrMagnitude < 0.05f;
        }

        public void BeginReturn() { }

        public bool UpdateReturn(float deltaTime)
        {
            transform.position = Vector3.MoveTowards(transform.position, home, returnSpeed * deltaTime);
            return (transform.position - home).sqrMagnitude < 0.05f;
        }

        public override void Push(Vector2 dir, float force, float stun)
        {
            base.Push(dir, force, stun);
            home += (Vector3)(dir * force * stun * 0.5f);
            attackCycle.ForceReturn(this);
        }
    }
}
