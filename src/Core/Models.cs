using System;
using System.Collections.Generic;
using System.Linq;

namespace KeyboardLayoutChanger
{
    internal enum KeyboardKind
    {
        Internal,
        External,
        Virtual
    }

    internal enum LayoutTarget
    {
        Japanese,
        Us
    }

    internal sealed class KeyboardDeviceInfo
    {
        public KeyboardDeviceInfo(string instanceId, string name, string parentId, KeyboardKind kind)
        {
            InstanceId = instanceId ?? string.Empty;
            Name = name ?? string.Empty;
            ParentId = parentId;
            Kind = kind;
        }

        public string InstanceId { get; }
        public string Name { get; }
        public string ParentId { get; }
        public KeyboardKind Kind { get; }

        public string KindLabel
        {
            get
            {
                switch (Kind)
                {
                    case KeyboardKind.Internal: return "内置";
                    case KeyboardKind.External: return "外接";
                    default: return "虚拟";
                }
            }
        }

        public string ShortId
        {
            get
            {
                if (string.IsNullOrEmpty(InstanceId))
                    return string.Empty;

                string[] parts = InstanceId.Split('\\');
                if (parts.Length >= 3)
                    return parts[0] + "\\" + parts[1];
                return InstanceId;
            }
        }
    }

    internal sealed class KeyboardSnapshot
    {
        public KeyboardSnapshot(IList<KeyboardDeviceInfo> devices)
        {
            Devices = devices ?? new List<KeyboardDeviceInfo>();
            HasInternal = Devices.Any(d => d.Kind == KeyboardKind.Internal);
            HasExternal = Devices.Any(d => d.Kind == KeyboardKind.External);
            Signature = string.Join("|", Devices
                .OrderBy(d => d.InstanceId, StringComparer.OrdinalIgnoreCase)
                .Select(d => ((int)d.Kind).ToString() + ":" + d.InstanceId));
        }

        public IList<KeyboardDeviceInfo> Devices { get; }
        public bool HasInternal { get; }
        public bool HasExternal { get; }
        public string Signature { get; }

        public LayoutTarget? DesiredTarget
        {
            get
            {
                if (HasExternal) return LayoutTarget.Us;
                if (HasInternal) return LayoutTarget.Japanese;
                return null;
            }
        }

        public string SceneText
        {
            get
            {
                if (HasExternal) return "外接键盘已连接";
                if (HasInternal) return "仅使用内置键盘";
                return "未检测到键盘";
            }
        }
    }

    internal static class LayoutNames
    {
        public static string Display(LayoutTarget target)
        {
            return target == LayoutTarget.Japanese ? "日式键盘" : "美式 QWERTY";
        }

        public static string ShortDisplay(LayoutTarget? target)
        {
            return target.HasValue ? Display(target.Value) : "未确定";
        }
    }
}
