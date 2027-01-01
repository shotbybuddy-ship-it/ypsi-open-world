using LilYpsi.People;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Makes the two animator controllers, his and hers: stand, walk and sprint in one blend, jump, sit at the wheel, and two
    /// taunts. PersonBody sets the numbers. Officers get a third one that can
    /// also stand with the pistol out. The punches and the moving pistol clips are not in here yet, they are for Milestone 2.
    /// </summary>
    static class MoveMaker
    {
        const string Folder = "Assets/_Project/Data/Moves/";

        public static AnimatorController Make(Frame who, bool officer = false)
        {
            bool she = who == Frame.Female;
            string group = she ? "Female" : "Male", path = Folder + (officer ? "Officer" : group) + ".controller";
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.DeleteAsset(path);
            AnimatorController all = AnimatorController.CreateAnimatorControllerAtPath(path);
            all.AddParameter("Blend", AnimatorControllerParameterType.Float);
            all.AddParameter(new AnimatorControllerParameter { name = "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            all.AddParameter("Jump", AnimatorControllerParameterType.Bool);
            all.AddParameter("Seated", AnimatorControllerParameterType.Bool);
            all.AddParameter("Emote", AnimatorControllerParameterType.Trigger);
            all.AddParameter("Which", AnimatorControllerParameterType.Int);
            AnimatorStateMachine states = all.layers[0].stateMachine;

            AnimatorState move = all.CreateBlendTreeInController("Move", out BlendTree tree);
            (tree.blendParameter, tree.useAutomaticThresholds) = ("Blend", false);
            tree.AddChild(MixamoImport.ClipOf(group, "idle"), 0f);
            tree.AddChild(MixamoImport.ClipOf(group, "walking"), 1f);
            tree.AddChild(MixamoImport.ClipOf(group, she ? "running" : "standard run"), 2f);
            (move.speedParameterActive, move.speedParameter) = (true, "Rate");
            states.defaultState = move;

            AnimatorState jump = State("Jump", MixamoImport.ClipOf(group, "jump"));
            Go(move, jump, 0.08f).AddCondition(AnimatorConditionMode.If, 0f, "Jump");
            Go(jump, move, 0.12f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Jump");

            // In and out of a car at once: nobody is seen half sitting.
            AnimatorState seated = State("Seated", MixamoImport.ClipOf("Shared", "Driving"));
            AnimatorStateTransition sit = states.AddAnyStateTransition(seated);
            (sit.hasExitTime, sit.duration, sit.canTransitionToSelf) = (false, 0f, false);
            sit.AddCondition(AnimatorConditionMode.If, 0f, "Seated");
            Go(seated, move, 0f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Seated");

            if (officer)
            {
                all.AddParameter("Armed", AnimatorControllerParameterType.Bool);
                AnimatorState aim = State("Aim", MixamoImport.ClipOf("Pistol", "pistol idle"));
                Go(move, aim, 0.18f).AddCondition(AnimatorConditionMode.If, 0f, "Armed");
                Go(aim, move, 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Armed");
            }

            string[] taunts = { "Taunt", "Taunt Gesture" };
            for (int i = 0; i < taunts.Length; i++)
            {
                AnimatorState taunt = State(taunts[i], MixamoImport.ClipOf("Shared", taunts[i]));
                AnimatorStateTransition start = Go(move, taunt, 0.2f), end = Go(taunt, move, 0.25f);
                start.AddCondition(AnimatorConditionMode.If, 0f, "Emote");
                start.AddCondition(AnimatorConditionMode.Equals, i, "Which");
                (end.hasExitTime, end.exitTime) = (true, 0.92f);
                Go(taunt, move, 0.15f).AddCondition(AnimatorConditionMode.Greater, 0.2f, "Blend");
                Go(taunt, jump, 0.08f).AddCondition(AnimatorConditionMode.If, 0f, "Jump");
            }
            EditorUtility.SetDirty(all);
            AssetDatabase.SaveAssets();
            return all;

            AnimatorState State(string name, Motion clip) { AnimatorState s = states.AddState(name); s.motion = clip; return s; }
            static AnimatorStateTransition Go(AnimatorState from, AnimatorState to, float time)
            {
                AnimatorStateTransition t = from.AddTransition(to);
                (t.hasExitTime, t.hasFixedDuration, t.duration) = (false, true, time);
                return t;
            }
        }
    }
}
