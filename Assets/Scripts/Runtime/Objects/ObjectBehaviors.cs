using UnityEngine;

namespace Inkventors.Objects
{
    /// <summary>Maps definition tags to behavior components.</summary>
    public static class ObjectBehaviors
    {
        public static void Install(ObjectTraits traits)
        {
            var go = traits.gameObject;
            var def = traits.definition;

            if (def.HasTag("carregavel")) Add<Carryable>(go);
            if (def.HasTag("escalavel")) Add<Climbable>(go);
            if (def.HasTag("elastico")) Add<Bouncy>(go);
            if (def.HasTag("apaga_fogo")) Add<Extinguisher>(go);
            if (def.HasTag("fogo")) Add<Fire>(go);
            if (def.HasTag("inflamavel")) Add<Flammable>(go);
            if (def.HasTag("explosivo")) Add<Explosive>(go);
            if (def.HasTag("quebravel")) Add<Breakable>(go);
            if (def.HasTag("corta")) Add<Cutter>(go);
            if (def.HasTag("flutua")) Add<Floater>(go);
            if (def.HasTag("animal")) Add<Animal>(go);
            if (def.HasTag("ponte")) traits.UseBaseCollider(0.3f);
            if (def.HasTag("flutua")) traits.UseBaseCollider(0.22f, 0.35f); // basket only
        }

        static T Add<T>(GameObject go) where T : Component =>
            go.TryGetComponent<T>(out var existing) ? existing : go.AddComponent<T>();
    }
}
