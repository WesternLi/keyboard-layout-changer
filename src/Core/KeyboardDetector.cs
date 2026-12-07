using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace KeyboardLayoutChanger
{
    internal sealed class KeyboardDetector
    {
        public KeyboardSnapshot Detect()
        {
            var devices = new List<KeyboardDeviceInfo>();
            IntPtr deviceInfoSet = IntPtr.Zero;

            try
            {
                Guid keyboardClass = SetupApiNative.GuidDevClassKeyboard;
                deviceInfoSet = SetupApiNative.SetupDiGetClassDevs(
                    ref keyboardClass, null, IntPtr.Zero, SetupApiNative.DIGCF_PRESENT);

                if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
                    return new KeyboardSnapshot(devices);

                var info = new SetupApiNative.SP_DEVINFO_DATA();
                info.cbSize = (uint)Marshal.SizeOf(typeof(SetupApiNative.SP_DEVINFO_DATA));

                for (uint index = 0; SetupApiNative.SetupDiEnumDeviceInfo(deviceInfoSet, index, ref info); index++)
                {
                    var idBuilder = new StringBuilder(512);
                    int required;
                    if (!SetupApiNative.SetupDiGetDeviceInstanceId(deviceInfoSet, ref info, idBuilder, idBuilder.Capacity, out required))
                        continue;

                    string instanceId = idBuilder.ToString();
                    if (string.IsNullOrWhiteSpace(instanceId))
                        continue;

                    if (!SetupApiNative.IsStarted(instanceId))
                        continue;

                    string name = GetDeviceName(deviceInfoSet, ref info);
                    string parentId = SetupApiNative.GetParentInstanceId(instanceId);
                    KeyboardKind kind = KeyboardClassifier.Classify(instanceId, parentId);

                    devices.Add(new KeyboardDeviceInfo(instanceId, name, parentId, kind));
                }
            }
            catch (Exception ex)
            {
                Log.Error("枚举键盘设备失败", ex);
            }
            finally
            {
                if (deviceInfoSet != IntPtr.Zero && deviceInfoSet != new IntPtr(-1))
                    SetupApiNative.SetupDiDestroyDeviceInfoList(deviceInfoSet);
            }

            devices.Sort((a, b) =>
            {
                int kind = ((int)a.Kind).CompareTo((int)b.Kind);
                return kind != 0 ? kind : string.Compare(a.InstanceId, b.InstanceId, StringComparison.OrdinalIgnoreCase);
            });

            return new KeyboardSnapshot(devices);
        }

        private static string GetDeviceName(IntPtr set, ref SetupApiNative.SP_DEVINFO_DATA info)
        {
            string friendly = ReadProperty(set, ref info, SetupApiNative.SPDRP_FRIENDLYNAME);
            if (!string.IsNullOrWhiteSpace(friendly))
                return friendly.Trim();

            string description = ReadProperty(set, ref info, SetupApiNative.SPDRP_DEVICEDESC);
            if (!string.IsNullOrWhiteSpace(description))
                return description.Trim();

            return "键盘设备";
        }

        private static string ReadProperty(IntPtr set, ref SetupApiNative.SP_DEVINFO_DATA info, uint property)
        {
            var buffer = new byte[2048];
            uint type;
            int required;
            if (!SetupApiNative.SetupDiGetDeviceRegistryProperty(set, ref info, property, out type, buffer, buffer.Length, out required))
                return null;

            if (required <= 0)
                return null;

            int length = Math.Min(required, buffer.Length);
            string value = Encoding.Unicode.GetString(buffer, 0, length);
            int nullIndex = value.IndexOf('\0');
            if (nullIndex >= 0)
                value = value.Substring(0, nullIndex);
            return value;
        }
    }

    internal static class KeyboardClassifier
    {
        public static KeyboardKind Classify(string instanceId, string parentId)
        {
            if (IsVirtual(instanceId))
                return KeyboardKind.Virtual;

            if (StartsWith(instanceId, "ACPI\\") || StartsWith(instanceId, "ACPI_HAL\\"))
                return KeyboardKind.Internal;

            if (StartsWith(instanceId, "USB\\") ||
                StartsWith(instanceId, "BTHENUM\\") ||
                StartsWith(instanceId, "BTHLE\\"))
                return KeyboardKind.External;

            if (StartsWith(instanceId, "HID\\"))
            {
                string current = parentId;
                for (int depth = 0; depth < 4 && !string.IsNullOrEmpty(current); depth++)
                {
                    if (StartsWith(current, "ACPI\\") || StartsWith(current, "ACPI_HAL\\"))
                        return KeyboardKind.Internal;

                    if (StartsWith(current, "USB\\") ||
                        StartsWith(current, "BTHENUM\\") ||
                        StartsWith(current, "BTHLE\\"))
                        return KeyboardKind.External;

                    if (!StartsWith(current, "HID\\"))
                        break;

                    current = SetupApiNative.GetParentInstanceId(current);
                }

                return KeyboardKind.External;
            }

            return KeyboardKind.External;
        }

        private static bool IsVirtual(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId))
                return true;

            return StartsWith(instanceId, "ROOT\\") ||
                   StartsWith(instanceId, "SWD\\") ||
                   instanceId.IndexOf("HID_DEVICE_SYSTEM_VHF", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   instanceId.IndexOf("VIRTUAL", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool StartsWith(string value, string prefix)
        {
            return value != null && value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }
    }
}
