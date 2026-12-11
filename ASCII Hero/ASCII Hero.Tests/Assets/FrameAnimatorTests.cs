using ASCII_Hero.Client.Game.Assets;

namespace ASCII_Hero.Tests.Assets;

/// <summary>
/// The frame stepping shared by sprite clips, world thumbnails and the parallax layer: each mode's
/// order of frames, starting direction and reverse playback.
/// </summary>
[TestClass]
public sealed class FrameAnimatorTests
{
    private static int[] Steps(AnimationMode mode, int frameCount, int startFrame, bool reverse, int steps)
    {
        var animator = new FrameAnimator();
        animator.Start(startFrame, frameCount, mode, reverse);
        var frames = new int[steps];
        for (var step = 0; step < steps; step++)
        {
            animator.AddProgress(1);
            animator.TryStep(1, frameCount, mode);
            frames[step] = animator.FrameIndex;
        }
        return frames;
    }

    [TestMethod]
    [DataRow(AnimationMode.Loop, 0, false, new[] { 1, 2, 0, 1 })]
    [DataRow(AnimationMode.Loop, 0, true, new[] { 2, 1, 0, 2 })]
    [DataRow(AnimationMode.Once, 0, false, new[] { 1, 2, 2, 2 })]
    [DataRow(AnimationMode.Once, 2, true, new[] { 1, 0, 0, 0 })]
    [DataRow(AnimationMode.PingPong, 0, false, new[] { 1, 2, 1, 0 })]
    [DataRow(AnimationMode.PingPong, 2, false, new[] { 1, 0, 1, 2 })]
    [DataRow(AnimationMode.PingPong, 1, true, new[] { 0, 1, 2, 1 })]
    [DataRow(AnimationMode.Off, 1, false, new[] { 1, 1, 1, 1 })]
    public void Steps_FollowTheMode(AnimationMode mode, int startFrame, bool reverse, int[] expectedFrames)
    {
        CollectionAssert.AreEqual(expectedFrames, Steps(mode, frameCount: 3, startFrame, reverse, steps: 4));
    }

    [TestMethod]
    public void TryStep_WaitsUntilEnoughProgressHasBuiltUp()
    {
        var animator = new FrameAnimator();
        animator.Start(0, 3, AnimationMode.Loop, reverse: false);

        animator.AddProgress(0.5);
        var steppedEarly = animator.TryStep(1, 3, AnimationMode.Loop);
        animator.AddProgress(1.6);
        var firstStep = animator.TryStep(1, 3, AnimationMode.Loop);
        var secondStep = animator.TryStep(1, 3, AnimationMode.Loop);
        var thirdStep = animator.TryStep(1, 3, AnimationMode.Loop);

        Assert.IsFalse(steppedEarly);
        Assert.IsTrue(firstStep);
        Assert.IsTrue(secondStep);
        Assert.IsFalse(thirdStep);
        Assert.AreEqual(2, animator.FrameIndex);
    }

    [TestMethod]
    [DataRow(0.0, 3)]
    [DataRow(1.0, 1)]
    public void TryStep_NeverStepsWithoutPositiveProgressPerFrameOrASecondFrame(double progressPerFrame, int frameCount)
    {
        var animator = new FrameAnimator();
        animator.Start(0, frameCount, AnimationMode.Loop, reverse: false);
        animator.AddProgress(5);

        Assert.IsFalse(animator.TryStep(progressPerFrame, frameCount, AnimationMode.Loop));
        Assert.AreEqual(0, animator.FrameIndex);
    }
}
