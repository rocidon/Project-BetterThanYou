using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClaudeScript
{
    public abstract class PlayerInputBase : NetworkBehaviour
    {
        [Header("Input System")]
        [SerializeField] private PlayerInput currentPlayerInput;
        
        protected void SetInstanceAction(ref InputAction action, InputActionReference refAction)
        {
            action = currentPlayerInput.actions.FindAction(refAction.action.id);
        }
    }
}

