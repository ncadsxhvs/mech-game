using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Mech
{
    public enum Team
    {
        Blue,
        Red,
    }

    public struct DamageInfo
    {
        public float amount;
        public Vector3 point;
        /// <summary>World direction the hit travels in, used for knockback.</summary>
        public Vector3 direction;
        public float knockback;
        /// <summary>Dealt by a blade or another close combat weapon. Staggers the victim for a moment.</summary>
        public bool melee;
        /// <summary>Knocks the victim down outright, whatever its knockdown gauge holds.</summary>
        public bool knocksDown;
        /// <summary>
        /// What the hit adds to the victim's knockdown gauge, which floors it once it reaches the victim's
        /// limit. Filled in by the weapon, see <see cref="Topple"/>.
        /// </summary>
        public float topple;
        /// <summary>
        /// The push drags the victim, as a chain blade's last cut hauls its target in: it carries the victim
        /// even while a stagger holds it where it stands.
        /// </summary>
        public bool hauls;
        /// <summary>
        /// The hit jolts the screen of the player whose mech it strikes, as a sniper round or a bazooka shell
        /// does. Which weapons do is set in <see cref="MechCombatRules.joltWeapons"/>.
        /// </summary>
        public bool jolts;
        /// <summary>Thruster gauge taken from a mech that is hit, on top of the damage.</summary>
        public float boostDrain;
        /// <summary>Dealt by a special move. Does not fill the attacker's SP gauge.</summary>
        public bool special;
        public GameObject source;
        /// <summary>
        /// Filled in when the hit lands: +1 when the attacker's type beats the victim's, -1 the other way round,
        /// 0 when the types do not matter. The amount already includes it.
        /// </summary>
        public int matchup;
        /// <summary>
        /// The hit says exactly where it struck the victim, as a shot does, so its grade depends on how near
        /// the middle of the body that was.
        /// </summary>
        public bool precise;
        /// <summary>Filled in when the hit lands: how well it landed. The amount already includes it.</summary>
        public DamageGrade grade;
        /// <summary>
        /// Filled in when the hit lands: the part of it a shield took. The amount is what was left over for the
        /// armour, without it.
        /// </summary>
        public float absorbed;
    }

    /// <summary>Anything that has health and can be locked on to.</summary>
    [AutoStaticsCleanup]
    public sealed partial class Damageable : MonoBehaviour
    {
        [Tooltip("Units on the same team cannot lock on to or damage each other.")]
        public Team team;
        [Tooltip("Decides which other types this unit hits harder and which hit it harder. None stays out of it.")]
        public MechType type;
        [Tooltip("Scales the damage of every hit this unit deals. Above one for an evolved mech.")]
        public float power = 1f;
        [Tooltip("Scales the base stats: armour and the damage of every hit, and through the type kit the speeds " +
                 "and the thruster gauge. Set by the fortune slip the pilot drew; one for everybody else.")]
        public float statScale = 1f;
        public float maxHealth = 100f;
        [Tooltip("Local position weapons and the lock-on reticle aim at.")]
        public Vector3 aimOffset = new Vector3(0f, 1f, 0f);
        public bool targetable = true;
        [Tooltip("A practice target. Bots leave it alone, and destroying it scores nothing.")]
        public bool practice;
        [Tooltip("Hidden by optical camouflage: nothing can track or lock on to the unit. Hits still land.")]
        public bool cloaked;
        [Tooltip("Hits do nothing while this is set, as during a special move.")]
        public bool invulnerable;

        /// <summary>Hits do nothing right now, whether switched off outright or for a time.</summary>
        public bool IsInvulnerable => invulnerable || Time.time < _invulnerableUntil;

        float _invulnerableUntil;

        /// <summary>Hits do nothing for this long from now, as after a knockdown. Never shortens a longer spell.</summary>
        public void MakeInvulnerable(float seconds) =>
            _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + seconds);

        public float Health { get; private set; }
        public float Health01 => maxHealth > 0f ? Health / maxHealth : 0f;
        public bool IsAlive => Health > 0f;
        public bool CanBeTargeted => targetable && !cloaked && IsAlive && isActiveAndEnabled;
        public Vector3 AimPoint => transform.TransformPoint(aimOffset);

        public event Action<DamageInfo> Damaged;
        /// <summary>A hit landed on any unit. The amount is what that unit actually lost.</summary>
        public static event Action<Damageable, DamageInfo> AnyDamaged;
        public event Action<Damageable> Died;
        /// <summary>A unit was destroyed, by the hit that comes with it. Its source is whoever dealt it.</summary>
        public static event Action<Damageable, DamageInfo> AnyDestroyed;
        /// <summary>A hit from this unit landed on another one. The amount is what the victim actually lost.</summary>
        public event Action<DamageInfo> DamageDealt;

        /// <summary>
        /// Set in an online match. Sees every hit before it lands, with the type bonus already counted, and
        /// returns true to take it over: the host's game then decides what the hit does and says so to every
        /// game, see <see cref="ApplyDecided"/>. Returns false to let the hit land here as usual.
        /// </summary>
        public static Func<Damageable, DamageInfo, bool> Decide { get; set; }

        /// <summary>Set in an online match: a repair goes to the host's game, which tells everybody.</summary>
        public static event Action<Damageable> Healed;
        /// <summary>A unit was repaired, by the armour it actually got back.</summary>
        public static event Action<Damageable, float> AnyRepaired;
        /// <summary>A unit was given a shield, by how much the shield grew.</summary>
        public static event Action<Damageable, float> AnyShielded;

        float _shield, _shieldEndsAt;

        /// <summary>
        /// A shield over the armour, which takes hits first until it is used up or runs out. Zero when there is
        /// none.
        /// </summary>
        public float Shield => IsAlive && Time.time < _shieldEndsAt ? _shield : 0f;

        /// <summary>
        /// Puts a shield on a unit that is standing, or adds to the one it has, up to a cap, and makes it last
        /// for so many seconds from now.
        /// </summary>
        public void GiveShield(float amount, float cap, float seconds)
        {
            if (!IsAlive || amount <= 0f || seconds <= 0f) return;
            float before = Shield;
            _shield = Mathf.Min(Mathf.Max(cap, amount), before + amount);
            _shieldEndsAt = Time.time + seconds;
            if (_shield > before) AnyShielded?.Invoke(this, _shield - before);
        }

        /// <summary>
        /// Lets the shield take what it can of a hit. On the host of an online match this happens once, where
        /// the hit is decided.
        /// </summary>
        public void Absorb(ref DamageInfo info)
        {
            float shield = Shield;
            if (shield <= 0f || info.amount <= 0f) return;
            info.absorbed = Mathf.Min(shield, info.amount);
            info.amount -= info.absorbed;
            _shield = shield - info.absorbed;
        }

        /// <summary>What the host of an online match says is left of the unit's shield after a hit.</summary>
        void SyncShield(float shield)
        {
            if (shield >= 0f && Time.time < _shieldEndsAt) _shield = shield;
        }

        static readonly List<Damageable> s_Active = new List<Damageable>();

        /// <summary>Every enabled Damageable in the loaded scenes.</summary>
        public static IReadOnlyList<Damageable> Active => s_Active;

        void Awake() => Health = maxHealth;
        void OnEnable() => s_Active.Add(this);
        void OnDisable() => s_Active.Remove(this);

        /// <returns>False when the hit did nothing: the unit is already destroyed, or it came from its own team.</returns>
        public bool ApplyDamage(DamageInfo info)
        {
            if (!IsAlive || IsInvulnerable || info.amount <= 0f) return false;
            Damageable attacker = null;
            if (info.source != null && info.source != gameObject &&
                info.source.TryGetComponent(out attacker))
            {
                if (attacker.team == team) return false; // no friendly fire
                info.matchup = MechTypes.Matchup(attacker.type, type);
                info.amount *= MechTypes.DamageMultiplier(attacker.type, type) * attacker.power * attacker.statScale;
            }

            DamageGrades.Apply(this, attacker, ref info);

            // The shot stops here as it would anyway, but what it did is for the host to say.
            if (Decide != null && Decide(this, info)) return true;

            Absorb(ref info);
            info.amount = Mathf.Min(info.amount, Health);
            Land(info, Health - info.amount, attacker);
            return true;
        }

        /// <summary>
        /// A hit the host of an online match decided: what it took and what armour is left. It lands whatever
        /// this game thinks of it.
        /// </summary>
        public void ApplyDecided(DamageInfo info, float healthLeft, float shieldLeft = -1f)
        {
            if (!IsAlive) return;
            SyncShield(shieldLeft);
            Damageable attacker = null;
            if (info.source != null && info.source != gameObject) info.source.TryGetComponent(out attacker);
            Land(info, Mathf.Clamp(healthLeft, 0f, maxHealth), attacker);
        }

        /// <summary>The armour the host of an online match says a standing unit has, as after a repair.</summary>
        public void SyncHealth(float health)
        {
            if (IsAlive && health > 0f) Health = Mathf.Min(maxHealth, health);
        }

        void Land(DamageInfo info, float healthLeft, Damageable attacker)
        {
            Health = healthLeft;
            Damaged?.Invoke(info);
            AnyDamaged?.Invoke(this, info);
            if (attacker != null) attacker.DamageDealt?.Invoke(info);
            if (Health <= 0f)
            {
                Died?.Invoke(this);
                AnyDestroyed?.Invoke(this, info);
            }
        }

        /// <summary>
        /// Open space between this unit's body and another's, zero when they touch. Units without a solid
        /// collider are measured from their aim points.
        /// </summary>
        public float GapTo(Damageable other)
        {
            float gap = float.PositiveInfinity;
            foreach (Collider mine in Body)
            {
                if (!mine.enabled) continue;
                foreach (Collider theirs in other.Body)
                {
                    if (!theirs.enabled) continue;
                    gap = Mathf.Min(gap, Gap(mine, theirs));
                }
            }

            return float.IsPositiveInfinity(gap) ? Vector3.Distance(AimPoint, other.AimPoint) : gap;
        }

        /// <summary>The point of this unit's body nearest to a world position.</summary>
        public Vector3 ClosestPointTo(Vector3 position)
        {
            Vector3 closest = AimPoint;
            float best = float.PositiveInfinity;
            foreach (Collider collider in Body)
            {
                if (!collider.enabled) continue;
                Vector3 point = collider.ClosestPoint(position);
                float distance = (point - position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                closest = point;
            }

            return closest;
        }

        Collider[] _body;

        /// <summary>The solid colliders that make up the unit. They do not change while it exists.</summary>
        Collider[] Body
        {
            get
            {
                if (_body == null)
                    _body = Array.FindAll(GetComponentsInChildren<Collider>(true), c => !c.isTrigger);
                return _body;
            }
        }

        /// <summary>
        /// Distance between two convex colliders, found by stepping back and forth between the nearest points.
        /// </summary>
        static float Gap(Collider a, Collider b)
        {
            Vector3 onA = a.ClosestPoint(b.bounds.center);
            Vector3 onB = b.ClosestPoint(onA);
            for (int i = 0; i < 4; i++)
            {
                onA = a.ClosestPoint(onB);
                onB = b.ClosestPoint(onA);
            }

            return Vector3.Distance(onA, onB);
        }

        public void Restore()
        {
            Health = maxHealth;
            _shield = _shieldEndsAt = 0f;
        }

        /// <summary>Repairs a unit that is still standing, up to its full armour.</summary>
        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            float before = Health;
            Health = Mathf.Min(maxHealth, Health + amount);
            Healed?.Invoke(this);
            if (Health > before) AnyRepaired?.Invoke(this, Health - before);
        }

        /// <summary>Changes how much armour the unit has and fills it up.</summary>
        public void SetMaxHealth(float value)
        {
            maxHealth = value;
            Health = value;
        }
    }
}
