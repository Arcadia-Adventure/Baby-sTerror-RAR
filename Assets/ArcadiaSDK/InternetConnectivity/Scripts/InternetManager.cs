using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InternetManager : MonoBehaviour
{
    
    string m_ReachabilityText;

    private bool isAvailable=true;
    private float timer = 0f;

    // Application.internetReachability is a system call on Android (a Binder IPC to
    // ConnectivityManager), so it is read once a second instead of every frame.
    const float CheckInterval = 1f;
    private float sinceCheck = 0f;

    void Update()
    {
        if (!isAvailable)
            return;

        sinceCheck += Time.deltaTime;
        if (sinceCheck < CheckInterval)
            return;

        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            timer += sinceCheck;
            if (timer > 3)
            {
                m_ReachabilityText = ":* Not Reachable";
                isAvailable = false;
                timer = 0;

                GameObject obj = Instantiate(Resources.Load<GameObject>("No Internet"));
                DontDestroyOnLoad(obj);
            }
        }
        else
        {
            m_ReachabilityText = ":* Connected";
        }

        sinceCheck = 0f;
    }
[ContextMenu("OnRetry")]
    public bool OnRetry()
    {
        if (Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork ||
            Application.internetReachability == NetworkReachability.ReachableViaLocalAreaNetwork)
        {
            isAvailable = true;
            return true;
        }
        else
        {
            return false;
        }
    }
}
