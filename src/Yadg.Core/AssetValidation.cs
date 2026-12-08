namespace Yadg.Core;

public static class AssetValidation
{
    public static YadgDocument AttachAndValidate(
        YadgDocument document,
        string workspaceRoot,
        List<Diagnostic> diagnostics,
        bool yolo = false
    )
    {
        Dictionary<string, YadgFigure> figures = new(StringComparer.Ordinal);

        foreach (var figure in document.Figures.Values)
        {
            if (figure.GeneratedSource is not null || figure.GeneratedSvg is not null)
            {
                figures[figure.Id] = figure;
                continue;
            }

            if (Path.GetExtension(figure.AssetPath).Equals(".svg", StringComparison.OrdinalIgnoreCase))
            {
                var svg = ReadUserSvg(figure, workspaceRoot);

                if (svg.Svg is null)
                {
                    diagnostics.Add(svg.Diagnostic!);
                    figures[figure.Id] = figure;
                }
                else
                {
                    figures[figure.Id] = figure with
                    {
                        GeneratedSvg = svg.Svg
                    };
                }

                continue;
            }

            var result = ReadAsset(figure, workspaceRoot);

            if (result.Asset is null)
            {
                diagnostics.Add(
                    yolo && result.Diagnostic!.Code is "YADG-FIGURE-005" or "YADG-FIGURE-007"
                        ? result.Diagnostic with
                        {
                            IsError = false,
                            IsDegradation = true,
                            Code = "YADG-YOLO-FIGURE-001",
                            Message = $"Figure '{figure.Id}' asset is unavailable; fallback: visible figure placeholder."
                        }
                        : result.Diagnostic!
                );

                figures[figure.Id] = figure;
            }
            else
            {
                figures[figure.Id] = figure with
                {
                    Asset = result.Asset
                };
            }
        }

        YadgBlock Map(YadgBlock block) => block switch
        {
            YadgFigure figure when figures.TryGetValue(figure.Id, out var attached) => attached,
            _ => block
        };

        var blocks = document.Blocks.Select(Map).ToArray();

        var sections = document.References.ToDictionary(
            pair => pair.Key,
            pair => pair.Value with { Body = pair.Value.Body.Select(Map).ToArray() },
            StringComparer.Ordinal
        );

        return document with
        {
            Blocks = blocks,
            References = sections,
            Figures = figures
        };
    }

    private static (string? Svg, Diagnostic? Diagnostic) ReadUserSvg(YadgFigure figure, string workspaceRoot)
    {
        try
        {
            if (figure.AssetPath.Contains("://", StringComparison.Ordinal)
                || figure.AssetPath.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                || Path.IsPathRooted(figure.AssetPath)
                || figure.AssetPath.Contains('*')
                || figure.AssetPath.Contains('?'))
                return (null, new(
                    "YADG-SVG-USER-002",
                    "SVG asset must be a local relative path within the workspace.",
                    true,
                    figure.SourcePath
                ));

            var sourceDirectory = Path.GetDirectoryName(figure.SourcePath) ?? workspaceRoot;
            var fullPath = Path.GetFullPath(Path.Combine(sourceDirectory, figure.AssetPath));
            var relative = Path.GetRelativePath(Path.GetFullPath(workspaceRoot), fullPath);

            if (relative == ".."
                || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                || Path.IsPathRooted(relative))
                return (null, new(
                    "YADG-SVG-USER-002",
                    "SVG asset must remain within the workspace.",
                    true,
                    figure.SourcePath
                ));

            for (var current = new DirectoryInfo(Path.GetDirectoryName(fullPath)!); current is not null; current = current.Parent)
            {
                if (current.Exists && (current.Attributes & FileAttributes.ReparsePoint) != 0)
                    return (null, new(
                        "YADG-SVG-USER-002",
                        "SVG asset paths cannot traverse reparse points.",
                        true,
                        figure.SourcePath
                    ));
            }

            FileInfo info = new FileInfo(fullPath);

            if (!info.Exists)
                return (null, new(
                    "YADG-SVG-USER-003",
                    $"SVG asset does not exist: '{fullPath}'.",
                    true,
                    figure.SourcePath
                ));

            if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length > UserSvgValidator.MaximumBytes)
                return (null, new(
                    "YADG-SVG-USER-002",
                    "SVG asset is linked or exceeds the 2 MiB limit.",
                    true,
                    fullPath
                ));

            using FileStream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);

            if (stream.Length > UserSvgValidator.MaximumBytes)
                return (null, new("YADG-SVG-USER-002", "SVG asset exceeds the 2 MiB limit.", true, fullPath));

            using MemoryStream memory = new MemoryStream();
            byte[] buffer = new byte[8192];
            int read;

            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (memory.Length + read > UserSvgValidator.MaximumBytes)
                    return (null, new("YADG-SVG-USER-002", "SVG asset exceeds the 2 MiB limit.", true, fullPath));

                memory.Write(buffer, 0, read);
            }

            var bytes = memory.ToArray();
            string content;

            try
            {
                content = new System.Text.UTF8Encoding(false, true).GetString(
                    bytes.AsSpan(bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? 3 : 0)
                );
            }
            catch (System.Text.DecoderFallbackException)
            {
                return (null, new("YADG-SVG-USER-001", "SVG file must be UTF-8 encoded.", true, fullPath));
            }

            var validation = UserSvgValidator.Validate(content);

            return validation.IsValid
                ? (content, null)
                : (null, new("YADG-SVG-USER-001", validation.Error ?? "SVG is invalid.", true, fullPath));
        }
        catch (Exception ex) when (
            ex is IOException
                or UnauthorizedAccessException
                or ArgumentException
        )
        {
            return (null, new("YADG-SVG-USER-003", $"Unable to read SVG asset: {ex.Message}", true, figure.SourcePath));
        }
    }

    private static (ImageAsset? Asset, Diagnostic? Diagnostic) ReadAsset(YadgFigure figure, string workspaceRoot)
    {
        if (figure.AssetPath.Contains("://", StringComparison.Ordinal)
            || figure.AssetPath.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return (null, new(
                "YADG-FIGURE-003",
                $"Remote and data URI assets are unsupported: '{figure.AssetPath}'.",
                true,
                figure.SourcePath
            ));
        }

        var sourceDirectory = Path.GetDirectoryName(figure.SourcePath) ?? workspaceRoot;
        var fullPath = Path.GetFullPath(Path.Combine(sourceDirectory, figure.AssetPath));
        var relative = Path.GetRelativePath(workspaceRoot, fullPath);

        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            return (null, new(
                "YADG-FIGURE-004",
                $"Figure asset must remain within the workspace: '{figure.AssetPath}'.",
                true,
                figure.SourcePath
            ));
        }

        if (!File.Exists(fullPath))
        {
            return (null, new(
                "YADG-FIGURE-005",
                $"Figure asset must be an existing file: '{figure.AssetPath}'.",
                true,
                figure.SourcePath
            ));
        }

        var extension = Path.GetExtension(fullPath).ToLowerInvariant();

        if (extension is not ".png"
            and not ".jpg"
            and not ".jpeg")
        {
            return (null, new(
                "YADG-FIGURE-006",
                $"Unsupported figure image format '{extension}'. Only PNG and JPEG are supported.",
                true,
                figure.SourcePath
            ));
        }

        try
        {
            var bytes = File.ReadAllBytes(fullPath);
            var dimensions = extension == ".png" ? ReadPng(bytes) : ReadJpeg(bytes);

            if (dimensions is null)
            {
                return (null, new(
                    "YADG-FIGURE-007",
                    $"Image is not a decodable {extension} asset: '{figure.AssetPath}'.",
                    true,
                    figure.SourcePath
                ));
            }

            return (new ImageAsset(
                fullPath,
                extension == ".png" ? "PNG" : "JPEG",
                dimensions.Value.Width,
                dimensions.Value.Height
            ), null);
        }
        catch (Exception ex)
        {
            return (null, new("YADG-FIGURE-007", $"Unable to read figure asset: {ex.Message}", true, figure.SourcePath));
        }
    }

    private static (int Width, int Height)? ReadPng(byte[] bytes)
    {
        if (bytes.Length < 24
            || bytes[0] != 137
            || bytes[1] != 80
            || bytes[2] != 78
            || bytes[3] != 71)
        {
            return null;
        }

        return (ReadInt32(bytes, 16), ReadInt32(bytes, 20));
    }

    private static (int Width, int Height)? ReadJpeg(byte[] bytes)
    {
        if (bytes.Length < 4
            || bytes[0] != 0xff
            || bytes[1] != 0xd8)
        {
            return null;
        }

        int i = 2;

        while (i + 9 < bytes.Length)
        {
            if (bytes[i] != 0xff)
            {
                i++;
                continue;
            }

            var marker = bytes[i + 1];

            i += 2;

            if (marker is 0xd8 or 0xd9)
            {
                continue;
            }

            if (i + 2 > bytes.Length)
            {
                return null;
            }

            var length = (bytes[i] << 8) | bytes[i + 1];

            if (length < 2 || i + length > bytes.Length)
            {
                return null;
            }

            if ((marker >= 0xc0 && marker <= 0xc3)
                || (marker >= 0xc5 && marker <= 0xc7)
                || (marker >= 0xc9 && marker <= 0xcb)
                || (marker >= 0xcd && marker <= 0xcf))
            {
                return ((bytes[i + 5] << 8) | bytes[i + 6], (bytes[i + 3] << 8) | bytes[i + 4]);
            }

            i += length;
        }

        return null;
    }

    private static int ReadInt32(byte[] bytes, int offset) => (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
}
