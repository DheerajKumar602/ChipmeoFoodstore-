using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace FoodstoreApi.Web.Conventions;

public class V2RouteConvention : IControllerModelConvention
{
    public void Apply(ControllerModel controller)
    {
        foreach (var selector in controller.Selectors)
        {
            if (selector.AttributeRouteModel?.Template is { } template)
            {
                selector.AttributeRouteModel.Template = AddVersionPrefix(template);
            }
        }

        foreach (var action in controller.Actions)
        {
            foreach (var selector in action.Selectors)
            {
                if (selector.AttributeRouteModel?.Template is { } template && IsAbsolute(template))
                {
                    selector.AttributeRouteModel.Template = $"~/{AddVersionPrefix(template)}";
                }
            }
        }
    }

    private static bool IsAbsolute(string template) =>
        template.StartsWith('/') || template.StartsWith("~/", StringComparison.Ordinal);

    private static string AddVersionPrefix(string template)
    {
        var normalized = template.TrimStart('~', '/');
        return normalized.Equals("v2", StringComparison.OrdinalIgnoreCase) ||
               normalized.StartsWith("v2/", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : $"v2/{normalized}";
    }
}
