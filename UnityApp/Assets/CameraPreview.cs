using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Android;
using System.Collections;

public class CameraCaller : MonoBehaviour
{
    public RawImage display;
    private WebCamTexture webCamTexture;
    private bool isCameraInitialized = false;

    void Start()
    {
        StartCoroutine(InitCameraRoutine());
    }

    IEnumerator InitCameraRoutine()
    {
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
        {
            Permission.RequestUserPermission(Permission.Camera);
            yield return new WaitUntil(() => Permission.HasUserAuthorizedPermission(Permission.Camera));
        }
#endif

        WebCamDevice[] devices = WebCamTexture.devices;
        if (devices.Length > 0)
        {
            string camName = devices[0].name;
            for (int i = 0; i < devices.Length; i++)
            {
                if (!devices[i].isFrontFacing)
                {
                    camName = devices[i].name;
                    break;
                }
            }

            webCamTexture = new WebCamTexture(camName, 640, 480, 30);
            display.texture = webCamTexture;
            webCamTexture.Play();
            isCameraInitialized = true;
            
            Debug.Log("手机摄像头启动成功");
        }
        else
        {
            Debug.LogWarning("未检测到摄像头设备");
        }

        yield break;
    }

    void OnDestroy()
    {
        if (webCamTexture != null)
        {
            webCamTexture.Stop();
            Destroy(webCamTexture);
        }
    }

    public bool IsCameraInitialized()
    {
        return isCameraInitialized;
    }

    public WebCamTexture GetWebCamTexture()
    {
        return webCamTexture;
    }
}