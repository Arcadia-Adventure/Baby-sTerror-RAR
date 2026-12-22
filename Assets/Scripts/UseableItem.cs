using UnityEngine;
public class UseableItem : PickableItem
{
    [Tooltip("Text on the Use button while holding this.")]
    public string useLabel = "Use";
    void OnEnable()
    {
        OnPick.AddListener(OnPickDevice);
        OnDrop.AddListener(OnDropDevice);
    }
    void OnDisable()
    {
        OnPick.RemoveListener(OnPickDevice);
        OnDrop.RemoveListener(OnDropDevice);
    }
    public virtual void OnPickDevice()
    {
        UIManager.Instance.SetUseDeviceButton(true, useLabel);
    }
    public virtual void OnDropDevice()
    {
        UIManager.Instance.SetUseDeviceButton(false);
    }
    public virtual void UseDevice()
    {
        Debug.Log("Using Device: " + transform.name);
    }
}
