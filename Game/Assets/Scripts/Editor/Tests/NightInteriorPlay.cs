using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

public sealed partial class WorkshopOrderSceneTests
{
    [UnityTest]
    public IEnumerator NightInteriorCornersKeepTheActorInFrame()
    {
        OpenTestScene(SceneTransitionState.WorkshopScenePath);
        yield return new EnterPlayMode();
        yield return SurveyInterior(false);
        yield return LoadSceneAndWait(SceneTransitionState.HomeSceneName);
        yield return SurveyInterior(true);
    }

    static IEnumerator SurveyInterior(bool home)
    {
        yield return Frames(6);
        var view=Camera.main;
        var follow=view.GetComponent<CameraFollow>();
        var canvas=Object.FindFirstObjectByType<WorkshopOrderGuide>()?.GetComponent<Canvas>();
        if (!canvas) canvas=Object.FindFirstObjectByType<Canvas>();
        Assert.NotNull(canvas);
        Vector3[] points=home ? new[]{new Vector3(5,1,-4),new Vector3(-6,1,4),new Vector3(-2,1,-13)}
            : new[]{new Vector3(11,1,5.4f),new Vector3(-10,1,6.3f),new Vector3(10.5f,1,-6.65f),
                new Vector3(0,1,2),new Vector3(-8.6f,1,-3),new Vector3(4,1,-3)};
        string prefix=home ? "home" : "workshop";
        try
        {
            for(int i=0;i<points.Length;i++)
            {
                MoveTo(points[i]);
                yield return Frames(2);
                foreach (float aspect in new[]{.75f,4f/3f,16f/9f,2.2f})
                {
                    view.aspect=aspect;
                    follow.SnapToTarget();
                    var p=follow.Target.position;
                    var feet=view.WorldToViewportPoint(p-Vector3.up);
                    var top=view.WorldToViewportPoint(p+Vector3.up*1.35f);
                    Assert.That(feet.x,Is.InRange(.09f,.91f),$"{prefix} {i} {aspect}脚下横向裁掉了");
                    Assert.That(feet.y,Is.InRange(.147f,.85f),$"{prefix} {i} {aspect}被底栏挡住");
                    Assert.Less(top.y,.948f,"头顶超出屏幕");
                    Assert.That(Vector3.Dot(view.transform.right,Vector3.right),Is.GreaterThan(.9999f));
                }
                view.aspect=16f/9f;
                follow.SnapToTarget();
                yield return Frames(2);
                CaptureVillageView(canvas,$"{prefix}-{i}");
            }
        }
        finally
        {
            if (view) view.ResetAspect();
        }
    }
}
