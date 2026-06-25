using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [SerializeField] private CarEngine carEngine;

    private void Update()
    {
        float horizontalInput = Input.GetAxisRaw("Horizontal");
        float verticalInput = Input.GetAxisRaw("Vertical");
        bool brakeInput = Input.GetKey(KeyCode.Space);

        carEngine.SetInput(horizontalInput, verticalInput, brakeInput);
    }
}
