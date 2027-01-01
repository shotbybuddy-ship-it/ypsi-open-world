using LilYpsi.People;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Makes the two animator controllers, his and hers: stand, walk and sprint in one blend, jump, sit at the wheel, and two
    /// taunts, and everything of a fight: fists up, three punches, standing and moving with the pistol out, and falling down.
    /// PersonBody sets the numbers and starts the punches. Officers have a third one of their own.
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

            // The pistol: the same blend as Move, with the pistol clips. They go at the speed of the clips without it.
            foreach (string name in new[] { "Armed", "Fighting", "Down" }) all.AddParameter(name, AnimatorControllerParameterType.Bool);
            all.AddParameter(new AnimatorControllerParameter { name = "Swing", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            AnimatorState aim = all.CreateBlendTreeInController("Aim", out BlendTree pistol);
            (pistol.blendParameter, pistol.useAutomaticThresholds) = ("Blend", false);
            Vector2 usual = she ? PersonBody.HerClipSpeeds : PersonBody.ClipSpeeds;
            AnimationClip calm = MixamoImport.ClipOf("Pistol", "pistol idle"), walks = MixamoImport.ClipOf("Pistol", "pistol walk"), runs = MixamoImport.ClipOf("Pistol", "pistol run");
            pistol.AddChild(calm, 0f);
            pistol.AddChild(walks, 1f);
            pistol.AddChild(runs, 2f);
            ChildMotion[] steps = pistol.children;
            steps[1].timeScale = Times(usual.x, walks);
            steps[2].timeScale = Times(usual.y, runs);
            pistol.children = steps;
            (aim.speedParameterActive, aim.speedParameter) = (true, "Rate");
            Go(move, aim, 0.14f).AddCondition(AnimatorConditionMode.If, 0f, "Armed");
            Go(aim, move, 0.15f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Armed");
            Go(aim, jump, 0.08f).AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            // Fists up while standing.
            AnimatorState fight = State("Fight", MixamoImport.ClipOf("Combat", "Fighting Idle"));
            AnimatorStateTransition up = Go(move, fight, 0.2f);
            up.AddCondition(AnimatorConditionMode.If, 0f, "Fighting");
            up.AddCondition(AnimatorConditionMode.Less, 0.15f, "Blend");
            Go(fight, move, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Fighting");
            Go(fight, move, 0.15f).AddCondition(AnimatorConditionMode.Greater, 0.2f, "Blend");
            Go(fight, jump, 0.08f).AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            // Jab, hook and elbow. Nothing leads to them here: PersonBody.Punch starts them, in the middle of anything.
            (string clip, float speed)[] punches = { ("Punching (2)", 1f), ("Hook (1)", 1.2f), ("Illegal Elbow Punch", 1.2f) };
            for (int i = 0; i < punches.Length; i++)
            {
                AnimatorState punch = State("Punch " + i, MixamoImport.ClipOf("Combat", punches[i].clip));
                (punch.speed, punch.speedParameterActive, punch.speedParameter) = (punches[i].speed, true, "Swing");
                Go(punch, aim, 0.12f).AddCondition(AnimatorConditionMode.If, 0f, "Armed");
                Go(punch, jump, 0.08f).AddCondition(AnimatorConditionMode.If, 0f, "Jump");
                AnimatorStateTransition away = Go(punch, move, 0.15f), end = Go(punch, fight, 0.25f);
                away.AddCondition(AnimatorConditionMode.Greater, 0.75f, "Blend");
                (away.hasExitTime, away.exitTime, end.hasExitTime, end.exitTime) = (true, 0.5f, true, 0.72f);
            }

            // Knocked out, from anything.
            AnimatorState down = State("Down", MixamoImport.ClipOf("Combat", "Dying"));
            down.speed = 1.35f;
            AnimatorStateTransition fall = states.AddAnyStateTransition(down);
            (fall.hasExitTime, fall.hasFixedDuration, fall.duration, fall.canTransitionToSelf) = (false, true, 0.12f, false);
            fall.AddCondition(AnimatorConditionMode.If, 0f, "Down");
            Go(down, move, 0f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Down");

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

            static float Times(float wanted, AnimationClip clip)
            {
                float own = new Vector2(clip.averageSpeed.x, clip.averageSpeed.z).magnitude;
                Debug.Log($"[Moves] {clip.name} goes {own:F2} m/s");
                return own > 0.3f ? wanted / own : 1f;
            }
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
