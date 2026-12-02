using System.ComponentModel.Composition;
using System.IO;
using System.Reflection;
using XrmToolBox.Extensibility;
using XrmToolBox.Extensibility.Interfaces;

namespace DynamicTouch.LookupFlowRuns.XrmToolBox;

[Export(typeof(IXrmToolBoxPlugin))]
[ExportMetadata("Name", "Power Automate Run History")]
[ExportMetadata(
    "Description",
    "Find Power Automate runs within a time range.")]
[ExportMetadata("SmallImageBase64", "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAABDklEQVR42uVXwRWCMAxN+pihTOFFWcAVZAdOjMOJHXQFF1AvTiFL6IlnH6RJaW1zMLeGvP40/T80CITZw+kNmWy6X9BdYylgXyJGA9zFQw1w1wwom9E8PQBAxd7T2H9J0w1lr8AFp9ZZE/CB5UhCnYTVLzZ53c4rX9208RXwEY7yU+Ccf2nIyVBSwQxCnZb7lsQBO/Zgx14EmP1SJaoYGT73x80c8SVqUuS2e1zZ2BAi6v8LtqggNXZTBZYbT91A+lINY/6GLrO5ew6Ji+JAaJcLiY8moaRz18/1Akx9kHCb100rNqxkGUqdUEoUSzzJuCoUbURUFVD7Uarfipez2v9VgJpYSw6oxjc2l5qOP6QSe0EHdeOwAAAAAElFTkSuQmCC")]
[ExportMetadata("BigImageBase64", "iVBORw0KGgoAAAANSUhEUgAAAFAAAABQCAYAAACOEfKtAAACY0lEQVR42u2czXHDIBBGBaMa7CpySdyAW4h70Mnl6OQerBbSgJVLqjBNJKfMZBSBgN3lT99eLazR0wOWhVHXIRA5Q1EaH97ev1sBYeZJJQPYEjgqSAVwNJAK4GggNeDRnl8DHg2iBjwaRA14NIgaWGihYR/NQhjIaSDsC7cQBnIZCPviLOxZ//R2/b8UGsamQfZS4Ja/tQpSS8KLuW5XAEOhtAgRs3AugLE2tWYhDARAAARAAESkX4mYYYyaUTlWJM/H3frb8XSpbymXIlzQbNelgKmW1QXJvC7GPl9wrpACaeZJkcdAXyi54HH+j4iBWzbmBCdto5knlX0MXEL/ej2TIGzBfz7urBCz1QNjZnCfB/+9RtLi7JOIrY3NPooxNpAcFpInkZh6YCi8l88PkTGPy9CiVyJUeCnyweT1wBD7JO7FbaFu3T5pC1FMqB3gWvflts9lIbUbw0B04UoBpjxpUPKpBhiYE2CoGWYYo9o0PQbG1AMla4ipI3s98HC7rqYyEonvWspCuQ97PTDGGDOMXfc4d7VGsZMIdz1Pqj5YBMDUW5Gc9y06jalhU6kYgFKFT8mKdHEGuiCGgnS1OZ4ubFaypjGpuhtlV67oNIbLQp+tSaQxGxBTzcxN1wO5IG69EArE4k9nUTbKqzidVdpEswWN82yhmSdVJcCcL2AJcJcFVc7xEBXpltfCNVi4awNtEEPGwR6dkJb26L8zyp6hxaQwmEQYEm69RhXhZx8MlEhjYKG/fTBQKpGGhX72OQ0ERD8eOqYR4AWMgXuHuPX8+I40URx8yZzY4/AtfQxVeeMHyJw8l2yltPsAAAAASUVORK5CYII=")]
[ExportMetadata("BackgroundColor", "SteelBlue")]
[ExportMetadata("PrimaryFontColor", "White")]
[ExportMetadata("SecondaryFontColor", "White")]
public sealed class LookupFlowRunsPlugin : PluginBase
{
    static LookupFlowRunsPlugin()
    {
        var assemblyPath = typeof(LookupFlowRunsPlugin).Assembly.Location;
        var dependencyDirectory = Path.Combine(
            Path.GetDirectoryName(assemblyPath)!,
            Path.GetFileNameWithoutExtension(assemblyPath));

        AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
        {
            var fileName = new AssemblyName(args.Name).Name + ".dll";
            var dependencyPath = Path.Combine(dependencyDirectory, fileName);
            return File.Exists(dependencyPath)
                ? Assembly.LoadFrom(dependencyPath)
                : null;
        };
    }

    public override IXrmToolBoxPluginControl GetControl() =>
        new LookupFlowRunsControl();
}
