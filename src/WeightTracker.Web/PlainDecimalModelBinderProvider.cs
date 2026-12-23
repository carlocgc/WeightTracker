using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;

namespace WeightTracker.Web;

/// <summary>Refuses thousands separators, which would read a decimal comma as nothing (83,4 as 834).</summary>
public sealed class PlainDecimalModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.UnderlyingOrModelType == typeof(decimal)
            ? new DecimalModelBinder(
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
                context.Services.GetRequiredService<ILoggerFactory>())
            : null;
}
