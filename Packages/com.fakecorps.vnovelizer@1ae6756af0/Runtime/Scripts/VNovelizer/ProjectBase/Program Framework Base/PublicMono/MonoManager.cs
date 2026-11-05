using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class MonoManager :BaseManager<MonoManager>
{
    public MonoController controller;
    public bool CanRunCoroutines => controller != null && !controller.IsQuitting && controller.isActiveAndEnabled;
    public MonoManager()
    {
        //保证了MonoController对象的唯一性
        GameObject obj = new GameObject("MonoController");
        controller = obj.AddComponent<MonoController>();
    }

    //给外部提供的添加帧更新事件的函数
    public void AddUpdateListener(UnityAction fun)
    {
        controller.AddUpdateListener(fun);

    }
    //给外部提供的移除帧更新事件的函数 
    public void RemoveUpdateListener(UnityAction fun)
    {
        controller.RemoveUpdateListener(fun);
    }

    public void AddApplicationQuitListener(UnityAction fun)
    {
        controller.AddApplicationQuitListener(fun);
    }

    public void RemoveApplicationQuitListener(UnityAction fun)
    {
        controller.RemoveApplicationQuitListener(fun);
    }

    public void AddApplicationPauseListener(UnityAction<bool> fun)
    {
        controller.AddApplicationPauseListener(fun);
    }

    public void RemoveApplicationPauseListener(UnityAction<bool> fun)
    {
        controller.RemoveApplicationPauseListener(fun);
    }

    public Coroutine StartCoroutine(IEnumerator routine)
    { 
        return CanRunCoroutines ? controller.StartCoroutine(routine) : null;
    }

    public Coroutine StartCoroutine(string methodName, object value)
    {
        return CanRunCoroutines ? controller.StartCoroutine(methodName, value) : null;
    }

    public Coroutine StartCoroutine(string methodName)
    { 
        return CanRunCoroutines ? controller.StartCoroutine(methodName) : null;
    }

    public Coroutine StartCoroutine_Auto(IEnumerator routine)
    { 
        return StartCoroutine(routine);
    }

    public void StopCoroutine(Coroutine routine)
    {
        // Unity destroys the host's coroutines with it. Cleanup may run later.
        if (controller != null && routine != null)
        {
            controller.StopCoroutine(routine);
        }
    }

    public void StopAllCoroutines()
    { 
        if (controller != null) controller.StopAllCoroutines();
    }
}
