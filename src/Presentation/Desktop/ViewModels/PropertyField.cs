using Structural.Analysis.AnalysisCases;
using Structural.Application.Commands;
using System.Globalization;
using System.IO;

namespace Structural.Hosts.Desktop;

internal sealed record PropertyField(string Key, string Label, object Initial, Option[]? Options = null);
