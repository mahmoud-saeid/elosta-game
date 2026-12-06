using UnityEngine;

namespace Elosta
{
    // One police car in the pursuit. The driving itself lives in GameRoot.Pursuit so the
    // roles read next to the original main.gd code.
    public class Cop : MonoBehaviour
    {
        public string role = "chase";
        public Vector3 bt;
        public float bt_t, leave_t, ram_t, grab, sh;
        // the two men he let out on foot
        public bool menOut;
        public System.Collections.Generic.List<Npc> men = new System.Collections.Generic.List<Npc>();
    }
}
