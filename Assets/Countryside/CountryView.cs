using UnityEngine;
using UnityEngine.InputSystem;

namespace TRINL.Countryside
{
    public sealed class CountryView : MonoBehaviour
    {
        public Transform[] viewpoints;
        public float speed = 2.3f;
        public void Go(int index)
        {
            var view = viewpoints[index];
            transform.SetPositionAndRotation(view.position,view.rotation);
        }
        void Update()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            if (k == null) return;
            for (int i=0;i<viewpoints.Length && i<9;i++)
                if (k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) Go(i);
            if (m != null && m.rightButton.isPressed)
            {
                Vector2 motion = m.delta.ReadValue()*.12f;
                var angles = transform.eulerAngles;
                transform.rotation = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0,angles.x)-motion.y,-89,89),angles.y+motion.x,0);
            }
            float Step(Key positive, Key negative) => (k[positive].isPressed?1:0)-(k[negative].isPressed?1:0);
            var move = new Vector3(Step(Key.D,Key.A),Step(Key.E,Key.Q),Step(Key.W,Key.S));
            transform.position += Quaternion.Euler(0,transform.eulerAngles.y,0)*Vector3.ClampMagnitude(move,1)
                *speed*Time.deltaTime*(k.leftShiftKey.isPressed?3:1);
        }
    }
}
