using UnityEngine;
using Unity;

class Rotate : MonoBehaviour
{
  [SerializeField]
  private Vector3 rotateAxis = new(0,1,0); 

  public void Update()
  {
    transform.Rotate(rotateAxis.normalized, Time.deltaTime * 360f * rotateAxis.magnitude);
  }
}