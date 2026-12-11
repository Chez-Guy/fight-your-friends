using UnityEngine;
using System.Collections;
public class BackgroundController : MonoBehaviour
{
    public GameObject player;
    public Vector3 startPos;

    void Start() {StartCoroutine(StartBackground());}
    IEnumerator StartBackground()
    {
        while(true)
        {
            yield return new WaitForSeconds(Random.Range(.2f, 1f));
            GameObject clone = Instantiate(player, startPos+Vector3.right*Random.Range(0, 21), Quaternion.identity);
            clone.SetActive(true);
        }
    }
}
