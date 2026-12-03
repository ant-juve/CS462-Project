using UnityEngine;

public class DoorController : MonoBehaviour
{
    public enum DoorType
    {
        Double,
        Single
    }

    [Header("Door Configuration")]
    public DoorType doorType = DoorType.Double;

    [Header("Double Door")]
    public Transform leftDoor;
    public Transform rightDoor;

    [Header("Single Door")]
    public Transform singleDoor;
    public Vector3 slideDirection = Vector3.up;

    [Header("Door Settings")]
    public float slideDistance = 1.5f;
    public float openSpeed = 2f;
    public float closeDelay = 3f;

    private Vector3 leftClosed;
    private Vector3 rightClosed;
    private Vector3 leftOpen;
    private Vector3 rightOpen;

    private Vector3 singleClosed;
    private Vector3 singleOpen;

    private bool isOpen = false;
    private bool robotInside = false;
    private float closeTimer;

    void Start()
    {
        if (doorType == DoorType.Double)
        {
            leftClosed = leftDoor.localPosition;
            rightClosed = rightDoor.localPosition;

            leftOpen = leftClosed +
                Vector3.left * slideDistance;

            rightOpen = rightClosed +
                Vector3.right * slideDistance;
        }
        else
        {
            singleClosed = singleDoor.localPosition;

            singleOpen = singleClosed +
                slideDirection.normalized * slideDistance;
        }
    }

    void Update()
    {
        bool fullyOpen;

        if (doorType == DoorType.Double)
        {
            Vector3 leftTarget =
                isOpen ? leftOpen : leftClosed;

            Vector3 rightTarget =
                isOpen ? rightOpen : rightClosed;

            leftDoor.localPosition = Vector3.MoveTowards(
                leftDoor.localPosition,
                leftTarget,
                openSpeed * Time.deltaTime
            );

            rightDoor.localPosition = Vector3.MoveTowards(
                rightDoor.localPosition,
                rightTarget,
                openSpeed * Time.deltaTime
            );

            fullyOpen =
                Vector3.Distance(
                    leftDoor.localPosition, leftOpen) < 0.01f &&
                Vector3.Distance(
                    rightDoor.localPosition, rightOpen) < 0.01f;
        }
        else
        {
            Vector3 singleTarget =
                isOpen ? singleOpen : singleClosed;

            singleDoor.localPosition = Vector3.MoveTowards(
                singleDoor.localPosition,
                singleTarget,
                openSpeed * Time.deltaTime
            );

            fullyOpen = Vector3.Distance(
                singleDoor.localPosition,
                singleOpen
            ) < 0.01f;
        }

        if (isOpen && fullyOpen && !robotInside)
        {
            closeTimer -= Time.deltaTime;

            if (closeTimer <= 0f)
            {
                CloseDoor();
            }
        }
    }

    public void OpenDoor()
    {
        isOpen = true;
        closeTimer = closeDelay;
    }

    public void CloseDoor()
    {
        if (!robotInside)
        {
            isOpen = false;
        }
    }

    public void SetRobotInside(bool inside)
    {
        robotInside = inside;

        if (inside)
        {
            OpenDoor();
        }
        else
        {
            closeTimer = closeDelay;
        }
    }
}