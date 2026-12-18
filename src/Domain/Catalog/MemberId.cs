using Structural.Core.Diagnostics;
namespace Structural.Core.Domain;

public readonly record struct MemberId(MemberFamily Family, string Label, string Story)
{
    public ObjectRef Location => new(Family.ToString(), Label, Story);
}
