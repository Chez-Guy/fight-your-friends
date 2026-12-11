using UnityEngine;

public class FloatingPlayer : MonoBehaviour
{
    private Vector3 endPos;
    //float speed = 1f;
    void Start()
    {
        gameObject.SetActive(true);
        endPos = new Vector3(transform.position.x, -5, transform.position.z);
    }
    void FixedUpdate()
    {
        transform.position = Vector3.Lerp(transform.position, endPos, .01f);
        if(transform.position.y < -4.5f) Destroy(gameObject);
        transform.Rotate(0, 0, transform.rotation.z + .1f);
    }
}
