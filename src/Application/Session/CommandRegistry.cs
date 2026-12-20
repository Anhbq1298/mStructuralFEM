using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;

using System.Collections.Immutable;

namespace Structural.Application.Sessions;

public sealed class CommandRegistry
{
    private readonly Dictionary<string, Type> commands = new(StringComparer.Ordinal);
    public IReadOnlyCollection<string> Names => commands.Keys;

    public CommandRegistry()
    {
        Register<AddPoint>();
        Register<MovePoint>();
        Register<DeletePoint>();
        Register<DeleteMember>();
        Register<DrawFrame>();
        Register<AssignSection>();
        Register<AssignReleases>();
        Register<AssignFrameSettings>();
        Register<AssignModifiers>();
        Register<AssignRole>();
        Register<DrawFloor>();
        Register<DrawWall>();
        Register<AssignShellSection>();
        Register<AssignAreaBehavior>();
        Register<AssignShellModifiers>();
        Register<DefineMaterial>();
        Register<DefineFrameSection>();
        Register<DefineShellSection>();
        Register<DefineLinkProperty>();
        Register<DefineDiaphragm>();
        Register<DefineGridSystem>();
        Register<DefineGroup>();
        Register<AssignPointSprings>();
        Register<AssignPointMass>();
        Register<AssignPointRestraints>();
        Register<AssignPointDiaphragm>();
        Register<AssignFrameMassWeight>();
        Register<AssignAreaModifiers>();
        Register<AssignAreaLabels>();
        Register<AssignAreaDiaphragm>();
        Register<AssignAreaAxes>();
        Register<DefineStories>();
        Register<DeleteDefinition>();
        Register<RenameDefinition>();
        Register<DrawOpening>();
        Register<AssignGroups>();
        Register<MergePoints>();
        Register<DefineLoadPattern>();
        Register<DefineUniformLoadSet>();
        Register<DefineSpectrumFunction>();
        Register<DefineLoadCase>();
        Register<DefineCombination>();
        Register<DefineMassSource>();
        Register<DefinePDelta>();
        Register<DefineMesh>();
        Register<AssignPointForce>();
        Register<AssignPointDisplacement>();
        Register<AssignFrameConcentratedLoad>();
        Register<AssignFrameDistributedLoad>();
        Register<AssignFrameLoadPoints>();
        Register<AssignFrameLoadProfile>();
        Register<AssignAreaUniformLoad>();
        Register<AssignAreaLoadSet>();
        Register<AssignDiaphragmLoad>();
        Register<ReplicateLinear>();
        Register<ReplicateRadial>();
        Register<ReplicateMirror>();
        Register<ReplicateToStories>();
        Register<ExtrudePoints>();
        Register<ExtrudeFrames>();
        Register<DrawOnGrid>();
        Register<AlignPoints>();
        Register<AlignPointsToCoordinate>();
        Register<DivideFrame>();
        Register<DivideFrameAtJoints>();
        Register<JoinFrames>();
        Register<ExtendFrame>();
        Register<ExtendFrameTo>();
        Register<ReverseFrame>();
        Register<DivideArea>();
        Register<SplitArea>();
        Register<MergeAreas>();
        Register<AddAreaVertex>();
        Register<RemoveAreaVertex>();
        Register<ChamferArea>();
        Register<CutOpening>();
        Register<MovePoints>();
        Register<SetCoordinates>();
    }

    public void Register<T>() where T : IModelCommand => commands.Add(typeof(T).Name, typeof(T));

    public Type Resolve(string name) => commands.TryGetValue(name, out var type) ? type :
        throw new InvalidDataException($"MS1300 Unknown command {name}.");

    /// <summary>Applies a batch and checks the result once. A state inside the batch may be incomplete, such as a diaphragm with its first joint.</summary>
    public PhysicalModel Apply(PhysicalModel model, ImmutableArray<IModelCommand> commands, CancellationToken token = default)
    {
        for (int i = 0; i < commands.Length; i++)
        {
            // A command that reads a checked model gets one, and the last command checks the result.
            bool check = i == commands.Length - 1 || commands[i + 1] is not ModelCommand;
            if (check || commands[i] is not ModelCommand command || Resolve(command.Name) != command.GetType()) model = Apply(model, commands[i], token);
            else model = command.ApplyUnchecked(model, token);
        }
        return model;
    }

    public PhysicalModel Apply(PhysicalModel model, IModelCommand command, CancellationToken token = default)
    {
        if (Resolve(command.Name) != command.GetType())
        {
            throw new InvalidDataException("MS1300 Command type does not match registration.");
        }
        if (command is not ModelCommand)
        {
            command.Validate(model, token).ThrowIfInvalid();
            var next = command.Apply(model, token);
            next.Validate(token).ThrowIfInvalid();
            return next with { Version = DocVersion.New() };
        }
        return command.Apply(model, token);
    }
}
