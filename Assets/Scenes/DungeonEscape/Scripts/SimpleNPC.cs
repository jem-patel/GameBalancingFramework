using GameBalancer.Framework;
using UnityEngine;

public class SimpleNPC : MonoBehaviour
{

    public Transform target;

    private Rigidbody rb;
    //public DungeonEscapeEnvController dungeonEscapeEnvController;

    [Balancer] public float m_DragonRunSpeed = 1;
    [Balancer] public float m_DragonRotationSpeed = 1;
    // public ForceMode walkForceMode;
    private Vector3 dirToGo;

    // private Vector3 m_StartingPos;
    // Start is called before the first frame update
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        // m_StartingPos = transform.position;
    }

    //void OnCollisionEnter(Collision col)
    //{       
    //    if (col.transform.CompareTag("portal"))
    //    {
    //        dungeonEscapeEnvController.BaddieTouchedBlock();
    //    }
    //}

    void FixedUpdate()
    {
        dirToGo = target.position - transform.position;
        dirToGo.y = 0;

        Quaternion targetRotation = Quaternion.LookRotation(dirToGo);
        rb.rotation = Quaternion.RotateTowards(rb.rotation, targetRotation, m_DragonRotationSpeed * Time.fixedDeltaTime);

        rb.MovePosition(transform.position + transform.forward * m_DragonRunSpeed * Time.deltaTime);
    }

    //public void SetRandomWalkSpeed()
    //{
    //    walkSpeed = walkSpeed;
    //}
}
