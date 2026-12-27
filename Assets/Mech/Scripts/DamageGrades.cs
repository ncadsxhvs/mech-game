using UnityEngine;

namespace Mech
{
    /// <summary>How well a hit landed. Every hit gets one, and it scales the damage. It is not a critical hit:
    /// no hit is left to chance alone.</summary>
    public enum DamageGrade : byte
    {
        /// <summary>A glancing hit on the edge of the body.</summary>
        Hit,
        /// <summary>A hit square on the body.</summary>
        Heavy,
        /// <summary>A hit in the back.</summary>
        Fatal,
    }

    /// <summary>
    /// Decides the grade of a hit and what it does to the damage.
    /// A hit in the back is always fatal.
    /// Otherwise a shot that says exactly where it struck is heavy near the middle of the body and a plain hit
    /// near its edge; a blade, a blast or a special move lands either way at even odds.
    /// </summary>
    public static class DamageGrades
    {
        // The numbers come from the combat rules, see MechCombatRules.
        public static Vector2 HitRange => MechCombatRules.Current.hitRange;
        public static Vector2 HeavyRange => MechCombatRules.Current.heavyRange;
        public static Vector2 FatalRange => MechCombatRules.Current.fatalRange;

        /// <summary>A hit counts as from behind when it comes from within this many degrees of straight behind.</summary>
        public static float BackDegrees => MechCombatRules.Current.backDegrees;

        /// <summary>
        /// A shot is heavy when it strikes within this fraction of the body's half width and half height from
        /// its middle, as seen along the shot.
        /// </summary>
        public static float CoreFraction => MechCombatRules.Current.coreFraction;

        /// <summary>The odds that a hit with no exact point is heavy rather than plain.</summary>
        public static float HeavyChance => MechCombatRules.Current.heavyChance;

        /// <summary>
        /// Every hit lands at exactly its listed damage, ungraded. The tests that count damage set it.
        /// </summary>
        public static bool Fixed;

        /// <summary>Where the odds come from, a number from 0 to 1. Tests replace it to pick an outcome.</summary>
        public static System.Func<float> Roll = () => Random.value;

        public static Vector2 RangeOf(DamageGrade grade) =>
            grade == DamageGrade.Fatal ? FatalRange : grade == DamageGrade.Heavy ? HeavyRange : HitRange;

        /// <summary>
        /// Grades a hit on a victim and scales its damage to match. The attacker may be missing, as for a hit
        /// that nobody dealt.
        /// </summary>
        public static void Apply(Damageable victim, Damageable attacker, ref DamageInfo info)
        {
            if (Fixed)
            {
                info.grade = DamageGrade.Heavy;
                return;
            }

            DamageGrade grade = FromBehind(victim, attacker, info) ? DamageGrade.Fatal
                : attacker != null && attacker.sureHeavy ? DamageGrade.Heavy
                : info.precise ? (OnCore(victim, info) ? DamageGrade.Heavy : DamageGrade.Hit)
                : Roll() < HeavyChance ? DamageGrade.Heavy : DamageGrade.Hit;

            Vector2 range = RangeOf(grade);
            // A sure heavy hit lands at the top of its range.
            float scale = grade == DamageGrade.Heavy && attacker != null && attacker.sureHeavy
                ? range.y
                : Mathf.Lerp(range.x, range.y, Roll());
            info.grade = grade;
            info.amount *= scale;
        }

        /// <summary>
        /// The hit came from behind the victim. A blade's hit comes from where its wielder stands; anything
        /// else comes from the way it travels, so a blast behind the victim counts too.
        /// </summary>
        public static bool FromBehind(Damageable victim, Damageable attacker, DamageInfo info)
        {
            Vector3 from = info.melee && attacker != null
                ? attacker.transform.position - victim.transform.position
                : -info.direction;
            from.y = 0f;
            Vector3 facing = victim.transform.forward;
            facing.y = 0f;
            if (from.sqrMagnitude < 0.0001f || facing.sqrMagnitude < 0.0001f) return false;
            return Vector3.Angle(-facing, from) <= BackDegrees;
        }

        /// <summary>The shot struck near the middle of the victim's body, as seen along the shot.</summary>
        public static bool OnCore(Damageable victim, DamageInfo info)
        {
            victim.Shape(out Vector3 centre, out float radius, out float halfHeight);
            Vector3 direction = info.direction.sqrMagnitude > 0.0001f ? info.direction.normalized : Vector3.forward;
            Vector3 offset = info.point - centre;
            // Only how far the shot passed from the middle counts, not how deep into the body it went.
            offset -= direction * Vector3.Dot(offset, direction);
            float across = new Vector2(offset.x, offset.z).magnitude / Mathf.Max(radius, 0.01f);
            float up = Mathf.Abs(offset.y) / Mathf.Max(halfHeight, 0.01f);
            return across * across + up * up <= CoreFraction * CoreFraction;
        }
    }

    public sealed partial class Damageable
    {
        [Tooltip("Every hit this unit deals that is not in the back lands as a heavy hit at the top of its range, " +
                 "as a skill could grant.")]
        public bool sureHeavy;

        /// <summary>
        /// The body hits are graded against: the unit's capsule, or a box around its solid colliders when it
        /// has none. The radius is half its width, and the half height is never less than the radius.
        /// </summary>
        public void Shape(out Vector3 centre, out float radius, out float halfHeight)
        {
            if (TryGetComponent(out CharacterController body))
            {
                Vector3 scale = transform.lossyScale;
                centre = transform.TransformPoint(body.center);
                radius = body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                halfHeight = Mathf.Max(body.height * 0.5f * Mathf.Abs(scale.y), radius);
                return;
            }

            Bounds bounds = default;
            bool any = false;
            foreach (Collider collider in Body)
            {
                if (!collider.enabled) continue;
                if (any) bounds.Encapsulate(collider.bounds);
                else bounds = collider.bounds;
                any = true;
            }

            if (!any)
            {
                centre = AimPoint;
                radius = 0.5f;
                halfHeight = 1f;
                return;
            }

            centre = bounds.center;
            radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
            halfHeight = Mathf.Max(bounds.extents.y, radius);
        }
    }
}
