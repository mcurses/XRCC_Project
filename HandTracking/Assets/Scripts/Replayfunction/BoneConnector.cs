using UnityEngine;

public class BoneConnector : MonoBehaviour
{
    public Transform startJoint;
    public Transform endJoint;
    public float boneWidth = 0.01f;
    
    void Update()
    {
        if (startJoint != null && endJoint != null)
        {
            UpdateBone();
        }
    }
    
    void UpdateBone()
    {
        Vector3 startPos = startJoint.position;
        Vector3 endPos = endJoint.position;
        
        // Position bone at midpoint
        transform.position = (startPos + endPos) * 0.5f;
        
        // Rotate bone to point from start to end
        Vector3 direction = endPos - startPos;
        if (direction != Vector3.zero)
        {
            transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(90, 0, 0);
        }
        
        // Scale bone to match distance
        float distance = Vector3.Distance(startPos, endPos);
        transform.localScale = new Vector3(boneWidth, distance * 0.5f, boneWidth);
    }
}
