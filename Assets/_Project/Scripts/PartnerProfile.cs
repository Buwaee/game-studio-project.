// Written with AI assistance (Claude); to be reviewed by Baha.
// Data of the partner detective. Efe fills it in:
// right-click in the Project window > Create > Truth or Lies Noir > Partner Profile

using UnityEngine;

namespace GameStudio
{
    [CreateAssetMenu(fileName = "NewPartner", menuName = "Truth or Lies Noir/Partner Profile")]
    public class PartnerProfile : ScriptableObject
    {
        [Tooltip("The partner detective's name as shown on screen.")]
        public string displayName;

        [Tooltip("System prompt given to the AI playing the partner. Gives hints, never states the answer directly.")]
        [TextArea(6, 20)]
        public string systemPrompt;
    }
}
