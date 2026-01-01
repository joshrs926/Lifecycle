using System;
using UnityEngine.LowLevel;
using System.Text;
using UnityEngine;
using UnityEngine.PlayerLoop;

/// <summary>
/// A utility class for inserting custom code into the Unity Player Loop. 
/// </summary>
public static class Lifecycle
{
    public static event Action EarlyFixedUpdate;
    public static event Action FixedUpdate;
    public static event Action LateFixedUpdate;
    public static event Action EarlyUpdate;
    public static event Action Update;
    public static event Action LateUpdate;

    static void InvokeEarlyFixedUpdate() => EarlyFixedUpdate?.Invoke();
    static void InvokeFixedUpdate() => FixedUpdate?.Invoke();
    static void InvokeLateFixedUpdate() => LateFixedUpdate?.Invoke();
    static void InvokeEarlyUpdate() => EarlyUpdate?.Invoke();
    static void InvokeUpdate() => Update?.Invoke();
    static void InvokeLateUpdate() => LateUpdate?.Invoke();
    
    public abstract class CustomEarlyFixedUpdate { }
    public abstract class CustomFixedUpdate { }
    public abstract class CustomLateFixedUpdate { }
    public abstract class CustomEarlyUpdate { }
    public abstract class CustomUpdate { }
    public abstract class CustomLateUpdate { }
    
    [RuntimeInitializeOnLoadMethod]
    static void Init()
    {
        InsertPlayerLoop<FixedUpdate.ScriptRunBehaviourFixedUpdate, CustomEarlyFixedUpdate>(Order.Before, InvokeEarlyFixedUpdate);
        InsertPlayerLoop<FixedUpdate.ScriptRunBehaviourFixedUpdate, CustomFixedUpdate>(Order.After, InvokeFixedUpdate);
        InsertPlayerLoop<CustomFixedUpdate, CustomLateFixedUpdate>(Order.After, InvokeLateFixedUpdate);
        InsertPlayerLoop<Update.ScriptRunBehaviourUpdate, CustomEarlyUpdate>(Order.Before, InvokeEarlyUpdate);
        InsertPlayerLoop<Update.ScriptRunBehaviourUpdate, CustomUpdate>(Order.After, InvokeUpdate);
        InsertPlayerLoop<PreLateUpdate.ScriptRunBehaviourLateUpdate, CustomLateUpdate>(Order.After, InvokeLateUpdate);
    }
    
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    static void SetupPlayModeCleanup()
    {
        UnityEditor.EditorApplication.playModeStateChanged += state =>
        {
            if (state is UnityEditor.PlayModeStateChange.ExitingPlayMode)
            {
                EarlyFixedUpdate = null;
                FixedUpdate = null;
                LateFixedUpdate = null;
                EarlyUpdate = null;
                Update = null;
                LateUpdate = null;
            }
        };
    }
#endif

    public static void InsertPlayerLoop<TExistingSystem, TNewSystem>(Order order, PlayerLoopSystem.UpdateFunction updateDelegate)
    {
        PlayerLoopSystem root = PlayerLoop.GetCurrentPlayerLoop();
        if (TryInsertRecursive(ref root))
        {
            PlayerLoop.SetPlayerLoop(root);
        }
        else
        {
            Debug.LogError($"[PlayerLoopUtility] Could not find system type '{typeof(TExistingSystem).FullName}'");
        }
        
        bool TryInsertRecursive(ref PlayerLoopSystem parent) 
        {
            if (parent.subSystemList != null)
            {
                for (int i = parent.subSystemList.Length - 1; i >= 0; i--)
                {
                    PlayerLoopSystem child = parent.subSystemList[i];
                    if (child.type == typeof(TExistingSystem))
                    {
                        PlayerLoopSystem newSystem = new()
                        {
                            type = typeof(TNewSystem),
                            updateDelegate = updateDelegate,
                        };
                        switch (order)
                        {
                            case Order.Before:
                                parent.subSystemList = Insert(parent.subSystemList, i, newSystem);
                                break;
                            case Order.After:
                                parent.subSystemList = Insert(parent.subSystemList, i + 1, newSystem);
                                break;
                            case Order.FirstChild:
                                child.subSystemList = Insert(child.subSystemList, 0, newSystem);
                                parent.subSystemList[i] = child;
                                break;
                            default:
                                throw new ArgumentOutOfRangeException(nameof(order), order, null);
                        }
                        return true;
                    }
                }
                for (int i = 0; i < parent.subSystemList.Length; i++)
                {
                    PlayerLoopSystem child = parent.subSystemList[i];
                    if (TryInsertRecursive(ref child))
                    {
                        parent.subSystemList[i] = child;
                        return true;
                    }
                }
            }
            return false;
        }
    }

    public enum Order
    {
        Before,
        After,
        FirstChild,
    }
    
    public static string GetPlayerLoopNames(bool fullName = false)
    {
        StringBuilder sb = new();
        Loop(PlayerLoop.GetCurrentPlayerLoop(), 0);
        return sb.ToString();
        void Loop(in PlayerLoopSystem current, int depth)
        {
            sb.Append(' ', depth * 4);
            sb.Append(current.type == null ? "root" : fullName ? current.type.FullName : current.type.Name);
            sb.Append("\n");
            if (current.subSystemList == null) return;
            foreach (PlayerLoopSystem child in current.subSystemList)
            {
                Loop(child, depth + 1);
            }
        }
    }
    
    static T[] Insert<T>(T[] array, int index, T item)
    {
        int sourceLength = array?.Length ?? 0;
        T[] newArray = new T[sourceLength + 1];
        for (int i = 0; i < index; i++)
        {
            newArray[i] = array[i];
        }
        newArray[index] = item;
        for (int i = index; i < sourceLength; i++)
        {
            newArray[i + 1] = array[i];
        }
        return newArray;
    }
    
#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Reset Player Loop")]
#endif    
    public static void ResetPlayerLoop()
    {
        PlayerLoop.SetPlayerLoop(PlayerLoop.GetDefaultPlayerLoop());
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Log Player Loop Names")]
#endif
    static void LogPlayerLoopNames()
    {
        Debug.Log(GetPlayerLoopNames());
    }
}