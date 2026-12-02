public static class FlowRunRecordUrlParser
{
    public static FlowRunRecordReference Parse(string recordUrl)
    {
        if (!Uri.TryCreate(recordUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps &&
             uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException(
                "Enter a full Dynamics record URL.");
        }

        Guid? recordId = null;
        string? entityLogicalName = null;
        foreach (var parameter in uri.Query.TrimStart('?').Split('&'))
        {
            var separator = parameter.IndexOf('=');
            if (separator < 0)
            {
                continue;
            }

            var name = Uri.UnescapeDataString(
                parameter.Substring(0, separator));

            var value = Uri.UnescapeDataString(
                    parameter.Substring(separator + 1))
                .Trim();

            if (name.Equals("etn", StringComparison.OrdinalIgnoreCase))
            {
                entityLogicalName = value;
            }
            else if (name.Equals("id", StringComparison.OrdinalIgnoreCase))
            {
                if (!Guid.TryParse(value.Trim('{', '}'), out var id) || id == Guid.Empty)
                {
                    throw new ArgumentException(
                        "The URL's id parameter must contain a valid record ID.");
                }

                recordId = id;
            }
        }

        return new FlowRunRecordReference(
            recordId ?? throw new ArgumentException("The URL must contain an id parameter."),
            new Uri(uri.GetLeftPart(UriPartial.Authority)),
            entityLogicalName);
    }
}
