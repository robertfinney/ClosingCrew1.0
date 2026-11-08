using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// The controls CrewMemberInput reacts to. GDD agency: 8-axis movement (WASD), attack (left click),
    /// dodge (space), pickup/equip (E), use item (1-3). Actions are proximity-triggered and need no button.
    /// </summary>
    public interface ICharacterInput
    {
        Vector2 Move { get; }
        bool AttackHeld { get; }
        bool DodgePressed { get; }
        bool InteractPressed { get; }
        bool ItemPressed(int index);
        bool TryGetAim(Vector3 origin, out Vector3 worldDirection);
    }

    /// <summary>Live player controls (keyboard + mouse, or a gamepad) through the prototype's PlayerInputSource.</summary>
    public class PlayerCharacterInput : ICharacterInput
    {
        readonly PlayerInputSource source;

        public PlayerCharacterInput(PlayerInputSource source) { this.source = source; }

        public Vector2 Move { get { return source.Move; } }
        public bool AttackHeld { get { return source.AttackHeld; } }
        public bool DodgePressed { get { return source.DodgePressed; } }
        public bool InteractPressed { get { return source.InteractPressed; } }
        public bool ItemPressed(int index) { return source.ItemPressed(index); }
        public bool TryGetAim(Vector3 origin, out Vector3 dir) { return source.TryGetAim(origin, out dir); }
    }

    /// <summary>
    /// Input set from code: used by automated tests, the Character Evaluator Agent and AI-driven characters.
    /// "Pressed" flags last exactly one CrewMemberInput update.
    /// </summary>
    public class ScriptedCharacterInput : ICharacterInput
    {
        public Vector2 move;
        public bool attackHeld;
        public bool dodge;
        public bool interact;
        public int item = -1;

        public Vector2 Move { get { return move; } }
        public bool AttackHeld { get { return attackHeld; } }
        public bool DodgePressed { get { return dodge; } }
        public bool InteractPressed { get { return interact; } }
        public bool ItemPressed(int index) { return item == index; }
        public bool TryGetAim(Vector3 origin, out Vector3 dir) { dir = Vector3.zero; return false; }

        /// <summary>Clears one-frame presses. Called by CrewMemberInput after it reads them.</summary>
        public void ConsumePresses()
        {
            dodge = false;
            interact = false;
            item = -1;
        }
    }
}
