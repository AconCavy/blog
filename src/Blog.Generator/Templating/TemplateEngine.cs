using System.Collections;
using System.Dynamic;
using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Blog.Generator.Templating;

public sealed class TemplateEngine : IDisposable, IAsyncDisposable
{
    private const string TemplateVirtualRoot = "/theme/templates";
    private readonly WebApplication _application;
    private readonly IRazorViewEngine _viewEngine;
    private readonly IModelMetadataProvider _metadataProvider;
    private readonly ITempDataProvider _tempDataProvider;

    public TemplateEngine(Assembly templateAssembly, Type[]? updatedTypes = null)
    {
        ArgumentNullException.ThrowIfNull(templateAssembly);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = templateAssembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = Environments.Production
        });
        builder.Services.AddControllersWithViews();
        builder.Services.Configure<RazorViewEngineOptions>(options =>
        {
            options.ViewLocationFormats.Clear();
            options.ViewLocationFormats.Add($"{TemplateVirtualRoot}/{{0}}.cshtml");
        });

        _application = builder.Build();
        UpdateCompiledViews(updatedTypes);
        _viewEngine = _application.Services.GetRequiredService<IRazorViewEngine>();
        _metadataProvider = _application.Services.GetRequiredService<IModelMetadataProvider>();
        _tempDataProvider = _application.Services.GetRequiredService<ITempDataProvider>();
    }

    public string Render(string templateName, IReadOnlyDictionary<string, object?> model) =>
        RenderAsync(templateName, model).GetAwaiter().GetResult();

    public async Task<string> RenderAsync(string templateName, IReadOnlyDictionary<string, object?> model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var viewPath = GetViewPath(templateName);
        var result = _viewEngine.GetView(executingFilePath: null, viewPath, isMainPage: true);
        if (!result.Success || result.View is null)
            throw new FileNotFoundException(
                $"Razor template was not found in the compiled application views: {templateName}. " +
                $"Searched: {string.Join(", ", result.SearchedLocations ?? [])}", viewPath);

        var httpContext = new DefaultHttpContext { RequestServices = _application.Services };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var viewData = new ViewDataDictionary(_metadataProvider, new ModelStateDictionary())
        {
            Model = ConvertModel(model)
        };
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var viewContext = new ViewContext(actionContext, result.View, viewData,
            new TempDataDictionary(httpContext, _tempDataProvider), output, new HtmlHelperOptions());

        await result.View.RenderAsync(viewContext);
        return output.ToString();
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public ValueTask DisposeAsync() => _application.DisposeAsync();

    private static string GetViewPath(string templateName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateName);
        var normalizedName = templateName.Replace('\\', '/');
        if (Path.IsPathRooted(templateName) || normalizedName.StartsWith('/') ||
            normalizedName.Split('/').Any(segment => segment is "" or "." or ".."))
            throw new InvalidOperationException($"Template path is outside the template directory: {templateName}");

        if (!normalizedName.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase))
            normalizedName += ".cshtml";
        return $"{TemplateVirtualRoot}/{normalizedName}";
    }

    private void UpdateCompiledViews(Type[]? updatedTypes)
    {
        if (updatedTypes is not { Length: > 0 }) return;

        var applicationPartManager = _application.Services.GetRequiredService<ApplicationPartManager>();
        foreach (var featureProvider in applicationPartManager.FeatureProviders)
        {
            if (featureProvider.GetType().FullName !=
                "Microsoft.AspNetCore.Mvc.ApplicationParts.RazorCompiledItemFeatureProvider")
                continue;

            var updateCache = featureProvider.GetType().GetMethod("UpdateCache",
                BindingFlags.Instance | BindingFlags.Public, binder: null, [typeof(Type[])], modifiers: null);
            updateCache?.Invoke(featureProvider, [updatedTypes]);
        }
    }

    private static object? ConvertModel(object? value)
    {
        if (value is IReadOnlyDictionary<string, object?> readOnlyDictionary)
        {
            IDictionary<string, object?> result = new ExpandoObject();
            foreach (var item in readOnlyDictionary) result[item.Key] = ConvertModel(item.Value);
            return result;
        }

        if (value is IDictionary<string, object?> dictionary)
        {
            IDictionary<string, object?> result = new ExpandoObject();
            foreach (var item in dictionary) result[item.Key] = ConvertModel(item.Value);
            return result;
        }

        if (value is IDictionary untypedDictionary)
        {
            IDictionary<string, object?> result = new ExpandoObject();
            foreach (DictionaryEntry item in untypedDictionary)
                if (item.Key is string key)
                    result[key] = ConvertModel(item.Value);
            return result;
        }

        if (value is IEnumerable sequence and not string)
            return sequence.Cast<object?>().Select(ConvertModel).ToArray();

        return value;
    }
}