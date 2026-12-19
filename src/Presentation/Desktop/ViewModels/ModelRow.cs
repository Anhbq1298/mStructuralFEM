using Structural.Analysis.Results;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;

namespace Structural.Hosts.Desktop;

internal sealed record ModelRow(IStructuralObject Item, string Kind, string Story)
{
    public string Caption => $"{Item.Label}     {Kind}   ·   {Story}";
}
