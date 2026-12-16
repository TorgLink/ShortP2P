using ShortP2P.Client.Groups.Models;
using Xunit;

namespace ShortP2P.Client.Tests.Groups;

public sealed class GroupAttachmentCompressPlannerTests
{
    [Fact]
    public void Plan_photo_under_limit_does_not_need_compression()
    {
        var policy = AttachmentPolicy.CreateDefault();
        var plan = GroupAttachmentCompressPlanner.Plan(policy, "image/jpeg", policy.MaxPhotoBytes / 2);
        Assert.True(plan.TypeAllowed);
        Assert.False(plan.NeedsCompression);
        Assert.Equal(GroupAttachmentKind.Photo, plan.Kind);
        Assert.Equal(GroupAttachmentCompressPlanner.MaxJpegQuality, plan.SuggestedJpegQuality);
    }

    [Fact]
    public void Plan_photo_over_limit_suggests_lower_quality()
    {
        var policy = AttachmentPolicy.CreateDefault();
        var plan = GroupAttachmentCompressPlanner.Plan(policy, "image/png", policy.MaxPhotoBytes * 4);
        Assert.True(plan.NeedsCompression);
        Assert.True(plan.SuggestedJpegQuality < GroupAttachmentCompressPlanner.MaxJpegQuality);
        Assert.True(plan.SuggestedJpegQuality >= GroupAttachmentCompressPlanner.MinJpegQuality);
    }

    [Fact]
    public void Plan_disallowed_type_is_not_compressible_offer()
    {
        var policy = AttachmentPolicy.CreateDefault();
        policy.AllowVideo = false;
        var plan = GroupAttachmentCompressPlanner.Plan(policy, "video/mp4", policy.MaxVideoBytes * 2);
        Assert.False(plan.TypeAllowed);
        Assert.False(plan.NeedsCompression);
    }
}
