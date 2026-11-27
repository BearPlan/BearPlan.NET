using System.Reflection;
using BearPlan.Core.Exception;

namespace BearPlan.Infrastructure.Global;

/// <summary>
/// 程序集类型加载器
/// </summary>
/// <remarks>
/// 承载项目专属程序集（Api/Business/Repository/Entity 等）的 public 类型缓存，
/// 供 Autofac 注册、Seed 建表扫描、Quartz 任务加载等项目级流程使用。
/// 因硬编码了业务程序集名，归 Infrastructure 而非业务中立的 Core。
/// </remarks>
public static class GlobalType
{
    public const string ApiAssembly = "BearPlan.Api";
    public const string CoreAssembly = "BearPlan.Core";
    public const string CommonAssembly = "BearPlan.Common";
    public const string IBusinessAssembly = "BearPlan.IBusiness";
    public const string BusinessAssembly = "BearPlan.Business";
    public const string RepositoryAssembly = "BearPlan.Repository";
    public const string TaskServiceAssembly = "BearPlan.TaskService";
    public const string EntityAssembly = "BearPlan.Entity";
    public const string ModelAssembly = "BearPlan.Models";
    public const string EventBusAssembly = "BearPlan.EventBus";

    public static readonly List<Type> ApiTypes;
    public static readonly List<Type> CoreTypes;
    public static readonly List<Type> CommonTypes;
    public static readonly List<Type> IBusinessTypes;
    public static readonly List<Type> BusinessTypes;
    public static readonly List<Type> RepositoryTypes;
    public static readonly List<Type> TaskServiceTypes;
    public static readonly List<Type> EntityTypes;
    public static readonly List<Type> ModelTypes;
    public static readonly List<Type> EventBusTypes;

    static GlobalType()
    {
        ApiTypes = LoadAssemblyTypes(ApiAssembly);
        CoreTypes = LoadAssemblyTypes(CoreAssembly);
        CommonTypes = LoadAssemblyTypes(CommonAssembly);
        IBusinessTypes = LoadAssemblyTypes(IBusinessAssembly);
        BusinessTypes = LoadAssemblyTypes(BusinessAssembly);
        RepositoryTypes = LoadAssemblyTypes(RepositoryAssembly);
        TaskServiceTypes = LoadAssemblyTypes(TaskServiceAssembly);
        EntityTypes = LoadAssemblyTypes(EntityAssembly);
        ModelTypes = LoadAssemblyTypes(ModelAssembly);
        EventBusTypes = LoadAssemblyTypes(EventBusAssembly);
    }

    private static List<Type> LoadAssemblyTypes(string dllName)
    {
        var assembly = LoadAssembly(dllName + ".dll");
        return assembly.GetTypes().Where(u => u.IsPublic).ToList();
    }

    private static Assembly LoadAssembly(string dllName)
    {
        var basePath = AppContext.BaseDirectory;
        var dllFile = Path.Combine(basePath, dllName);
        if (!File.Exists(dllFile))
        {
            throw new BusException($"{dllName} 文件未生成, 编译项目成功后重试！");
        }

        return Assembly.LoadFrom(dllFile);
    }
}
