using System.ComponentModel.DataAnnotations;

namespace BearPlan.Common.Enums;

/// <summary>
/// 客户端运行平台（应用版本分发场景，对应 Node process.platform 取值）
/// </summary>
public enum PlatformEnum
{
    /// <summary>
    /// IBM AIX（Power 系列 Unix）
    /// </summary>
    [Display(Name = "aix")]
    Aix = 1,

    /// <summary>
    /// Android
    /// </summary>
    [Display(Name = "android")]
    Android = 2,

    /// <summary>
    /// macOS（Darwin 内核）
    /// </summary>
    [Display(Name = "darwin")]
    Darwin = 3,

    /// <summary>
    /// FreeBSD
    /// </summary>
    [Display(Name = "freebsd")]
    Freebsd = 4,

    /// <summary>
    /// Haiku（开源桌面系统）
    /// </summary>
    [Display(Name = "haiku")]
    Haiku = 5,

    /// <summary>
    /// Linux
    /// </summary>
    [Display(Name = "linux")]
    Linux = 6,

    /// <summary>
    /// OpenBSD
    /// </summary>
    [Display(Name = "openbsd")]
    Openbsd = 7,

    /// <summary>
    /// SunOS（Solaris / Illumos）
    /// </summary>
    [Display(Name = "sunos")]
    Sunos = 8,

    /// <summary>
    /// Windows（32/64 位统称，对应 Node win32）
    /// </summary>
    [Display(Name = "win32")]
    Win32 = 9,

    /// <summary>
    /// Cygwin（Windows 上的 POSIX 兼容层）
    /// </summary>
    [Display(Name = "cygwin")]
    Cygwin = 10,

    /// <summary>
    /// NetBSD
    /// </summary>
    [Display(Name = "netbsd")]
    Netbsd = 11,
}
