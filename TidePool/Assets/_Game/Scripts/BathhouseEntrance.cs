using UnityEngine;
using UnityEngine.SceneManagement;

//第一关通往螺旋澡堂的换场触发器
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class BathhouseEntrance : MonoBehaviour
{
    const string Destination = "Assets/_Game/Scenes/Bathhouse_Spiral_03.unity";

    [SerializeField] private CharacterController player;
    [SerializeField] private PoolWaterCycle waterCycle;

    private AsyncOperation loading;
    public bool IsLoading => loading != null;

    private void OnTriggerEnter(Collider other)
    {
        //确认进入触发区的是玩家、玩法输入可用，且尚未开始换场
        if (!isActiveAndEnabled || IsLoading || other != player || !waterCycle ||
            TidePool.Settings.SettingsHost.BlocksGameplayInput)
            return;

        //玩家拾取信件后，只有在涨水途中才能进入澡堂
        if (waterCycle.CurrentPhase != PoolWaterCycle.Phase.Filling ||
            !waterCycle.letter || !waterCycle.letter.PickedUp)
            return;

        //检查澡堂是否已加入当前构建场景列表
        int sceneIndex = SceneUtility.GetBuildIndexByScenePath(Destination);
        if (sceneIndex < 0)
        {
            Debug.LogError($"Add {Destination} to the active build scene list to open the bathhouse.", this);
            return;
        }

        //异步加载澡堂，替换当前泳池关卡
        loading = SceneManager.LoadSceneAsync(sceneIndex, LoadSceneMode.Single);
    }
}