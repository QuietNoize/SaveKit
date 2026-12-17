namespace QuietNoize.SaveKit.Samples.HDRP
{
    using UnityEngine;

    /// <summary>
    /// Base class for interactive lab devices (terminals, chests, fabricators, portals).
    /// </summary>
    [AddComponentMenu("")]
    public abstract class LabInteractable : MonoBehaviour
    {
        public abstract string GetPrompt(LabPlayerController player);
        public abstract void Interact(LabPlayerController player);
    }
}
