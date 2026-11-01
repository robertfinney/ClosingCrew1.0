using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Builds a placeholder crew member body from primitives using the player's chosen details.
    /// </summary>
    public static class CrewLook
    {
        /// <summary>Returns the visual root (rotates to face). Weapon pivot is returned via out param.</summary>
        public static Transform Build(Transform parent, CrewDetails d, Color vestColor, out Transform weaponPivot, out Transform carryPoint)
        {
            Transform root = Art.Empty("Visual", parent, parent.position).transform;
            Color skin = CrewDetails.SkinColors[d.skin];
            Color hair = CrewDetails.HairColors[d.hairColor];
            Color eye = CrewDetails.EyeColors[d.eye];

            Art.Prim(PrimitiveType.Capsule, "Body", root, new Vector3(0f, 0.85f, 0f), new Vector3(0.75f, 0.65f, 0.6f), new Color(0.2f, 0.2f, 0.22f), false);
            Art.Box("Vest", root, new Vector3(0f, 1.0f, 0f), new Vector3(0.8f, 0.6f, 0.62f), vestColor, false);
            Art.Box("NameTag", root, new Vector3(0.15f, 1.15f, 0.32f), new Vector3(0.18f, 0.08f, 0.02f), Color.white, false);
            Art.Prim(PrimitiveType.Sphere, "Head", root, new Vector3(0f, 1.6f, 0f), new Vector3(0.5f, 0.5f, 0.5f), skin, false);
            Art.Prim(PrimitiveType.Sphere, "EyeL", root, new Vector3(-0.1f, 1.65f, 0.22f), new Vector3(0.08f, 0.08f, 0.05f), eye, false);
            Art.Prim(PrimitiveType.Sphere, "EyeR", root, new Vector3(0.1f, 1.65f, 0.22f), new Vector3(0.08f, 0.08f, 0.05f), eye, false);

            switch (d.hairStyle)
            {
                case 1: Art.Box("Hair", root, new Vector3(0f, 1.8f, -0.02f), new Vector3(0.48f, 0.14f, 0.48f), hair, false); break;
                case 2: Art.Box("Hair", root, new Vector3(0f, 1.9f, 0f), new Vector3(0.1f, 0.25f, 0.5f), hair, false); break;
                case 3:
                    Art.Box("Hair", root, new Vector3(0f, 1.78f, -0.05f), new Vector3(0.52f, 0.18f, 0.5f), hair, false);
                    Art.Box("HairBack", root, new Vector3(0f, 1.45f, -0.22f), new Vector3(0.5f, 0.6f, 0.12f), hair, false);
                    break;
                case 4:
                    Art.Box("Hair", root, new Vector3(0f, 1.78f, -0.02f), new Vector3(0.48f, 0.12f, 0.48f), hair, false);
                    Art.Prim(PrimitiveType.Sphere, "Knot", root, new Vector3(0f, 1.98f, -0.05f), new Vector3(0.2f, 0.2f, 0.2f), hair, false);
                    break;
            }

            switch (d.facialHair)
            {
                case 1: Art.Box("Mustache", root, new Vector3(0f, 1.52f, 0.23f), new Vector3(0.22f, 0.05f, 0.05f), hair, false); break;
                case 2: Art.Box("Goatee", root, new Vector3(0f, 1.4f, 0.2f), new Vector3(0.12f, 0.12f, 0.08f), hair, false); break;
                case 3: Art.Box("Beard", root, new Vector3(0f, 1.45f, 0.12f), new Vector3(0.44f, 0.22f, 0.3f), hair, false); break;
            }

            weaponPivot = Art.Empty("WeaponPivot", root, root.position + new Vector3(0f, 1.0f, 0f)).transform;
            carryPoint = Art.Empty("CarryPoint", root, root.position + new Vector3(0f, 2.3f, 0f)).transform;
            return root;
        }
    }
}
