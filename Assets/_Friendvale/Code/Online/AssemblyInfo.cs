using System.Runtime.CompilerServices;
using UnityEngine.Scripting;

[assembly: InternalsVisibleTo("Friendvale.Tests.Online")]
[assembly: AlwaysLinkAssembly] // nothing refers to this module, so tell the build to keep its start code
