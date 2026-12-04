using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools
{
    public static class BuildSlimeAnimation
    {
        #region Variables & Serialized Fields
        private const string Folder = "Assets/Main/Animations/Slime";
        private const string PrefabPath = "Assets/Main/Prefabs/Slime.prefab";
        private const string ModelPath = "Assets/Main/Models/Slime.fbx";
        private const string ControllerPath = Folder + "/Slime.controller";
        private const string IdleName = "SlimeCubeIdle";
        private const string JumpName = "SlimeCubeJump";
        private const string TriggerName = "Bounce";
        private const float TransitionDuration = 0.04f;
        #endregion

        #region Unity Lifecycle
        #endregion

        #region Public API
        public static string Build()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Configure slime in Edit Mode.");
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                throw new InvalidOperationException("Slime controller already exists; inspect it instead of overwriting.");
            if (!AssetDatabase.IsValidFolder("Assets/Main/Animations"))
                AssetDatabase.CreateFolder("Assets/Main", "Animations");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Main/Animations", "Slime");
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__")).ToArray();
            AnimationClip idle = CopyClip(clips.Single(clip => clip.name.EndsWith("|" + IdleName)), IdleName, true);
            AnimationClip jump = CopyClip(clips.Single(clip => clip.name.EndsWith("|" + JumpName)), JumpName, false);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(TriggerName, AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState idleState = machine.AddState(IdleName, new Vector3(260f, 60f, 0f));
            idleState.motion = idle;
            idleState.writeDefaultValues = false;
            AnimatorState jumpState = machine.AddState(JumpName, new Vector3(520f, 60f, 0f));
            jumpState.motion = jump;
            jumpState.writeDefaultValues = false;
            machine.defaultState = idleState;
            AnimatorStateTransition bounce = machine.AddAnyStateTransition(jumpState);
            bounce.hasExitTime = false;
            bounce.hasFixedDuration = true;
            bounce.duration = TransitionDuration;
            bounce.canTransitionToSelf = true;
            bounce.AddCondition(AnimatorConditionMode.If, 0f, TriggerName);
            AnimatorStateTransition settle = jumpState.AddTransition(idleState);
            settle.hasExitTime = true;
            settle.exitTime = 1f;
            settle.hasFixedDuration = true;
            settle.duration = TransitionDuration;

            GameObject prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Animator animator = prefab.GetComponent<Animator>();
                if (animator == null)
                    animator = prefab.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Component trampoline = prefab.GetComponent(Type.GetType("Game.Gameplay.Trampoline, Assembly-CSharp", true));
                SerializedObject serialized = new SerializedObject(trampoline);
                SerializedProperty animatorReference = serialized.FindProperty("_animator");
                if (animatorReference == null)
                    throw new InvalidOperationException("Compile the updated Trampoline script first.");
                animatorReference.objectReferenceValue = animator;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
            AssetDatabase.SaveAssets();
            Selection.activeObject = controller;
            return "Created Slime controller and clips. Wired prefab Animator and Trampoline reference. Idle loops; Bounce triggers Jump; Jump returns to Idle.";
        }
        #endregion

        #region Private Logic Methods
        private static AnimationClip CopyClip(AnimationClip source, string name, bool loop)
        {
            AnimationClip clip = UnityEngine.Object.Instantiate(source);
            clip.name = name;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, Folder + "/" + name + ".anim");
            return clip;
        }
        #endregion

        #region Event Handlers
        #endregion
    }
}
