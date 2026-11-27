using System.ComponentModel.DataAnnotations;

namespace BearPlan.Common.Enums;

/// <summary>
/// CPU 架构（应用版本分发场景，对应 Node process.arch 取值）
/// </summary>
public enum ArchEnum
{
    /// <summary>
    /// ARM（32 位 ARM）
    /// </summary>
    [Display(Name = "arm")]
    Arm = 1,

    /// <summary>
    /// ARM64（Apple Silicon / 鲲鹏等 64 位 ARM）
    /// </summary>
    [Display(Name = "arm64")]
    Arm64 = 2,

    /// <summary>
    /// IA32（32 位 x86，Node 在 32 位 Intel 架构上的标识）
    /// </summary>
    [Display(Name = "ia32")]
    Ia32 = 3,

    /// <summary>
    /// LoongArch 64（龙芯）
    /// </summary>
    [Display(Name = "loong64")]
    Loong64 = 4,

    /// <summary>
    /// MIPS（大端 32 位）
    /// </summary>
    [Display(Name = "mips")]
    Mips = 5,

    /// <summary>
    /// MIPS（小端 32 位）
    /// </summary>
    [Display(Name = "mipsel")]
    Mipsel = 6,

    /// <summary>
    /// PowerPC（32 位大端）
    /// </summary>
    [Display(Name = "ppc")]
    Ppc = 7,

    /// <summary>
    /// PowerPC 64 位大端
    /// </summary>
    [Display(Name = "ppc64")]
    Ppc64 = 8,

    /// <summary>
    /// RISC-V 64 位
    /// </summary>
    [Display(Name = "riscv64")]
    Riscv64 = 9,

    /// <summary>
    /// S/390（31 位 IBM 大型机）
    /// </summary>
    [Display(Name = "s390")]
    S390 = 10,

    /// <summary>
    /// S/390x（64 位 IBM 大型机）
    /// </summary>
    [Display(Name = "s390x")]
    S390x = 11,

    /// <summary>
    /// x64（Intel/AMD 64 位）
    /// </summary>
    [Display(Name = "x64")]
    X64 = 12,
}
