using System;
using System.Runtime.InteropServices;
using System.Text;

namespace KeyboardLayoutChanger
{
    internal static class SetupApiNative
    {
        public static readonly Guid GuidDevClassKeyboard =
            new Guid("4D36E96B-E325-11CE-BFC1-08002BE10318");

        public const uint DIGCF_PRESENT = 0x00000002;

        public const uint SPDRP_DEVICEDESC = 0x00000000;
        public const uint SPDRP_FRIENDLYNAME = 0x0000000C;

        public const uint DN_STARTED = 0x00000008;
        public const uint DN_HAS_PROBLEM = 0x00000400;
        public const int CR_SUCCESS = 0;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, string enumerator, IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SP_DEVINFO_DATA deviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInstanceId(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, StringBuilder deviceInstanceId, int deviceInstanceIdSize, out int requiredSize);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceRegistryProperty(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, uint property, out uint propertyRegDataType, byte[] propertyBuffer, int propertyBufferSize, out int requiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int CM_Locate_DevNode(out uint devInst, string deviceId, uint flags);

        [DllImport("cfgmgr32.dll")]
        public static extern int CM_Get_Parent(out uint parentDevInst, uint devInst, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        public static extern int CM_Get_Device_ID(uint devInst, StringBuilder buffer, int bufferLen, uint flags);

        [DllImport("cfgmgr32.dll")]
        public static extern int CM_Get_DevNode_Status(out uint status, out uint problemNumber, uint devInst, uint flags);

        public static string GetParentInstanceId(string instanceId)
        {
            try
            {
                uint devInst;
                if (CM_Locate_DevNode(out devInst, instanceId, 0) != CR_SUCCESS)
                    return null;

                uint parent;
                if (CM_Get_Parent(out parent, devInst, 0) != CR_SUCCESS)
                    return null;

                var buffer = new StringBuilder(512);
                if (CM_Get_Device_ID(parent, buffer, buffer.Capacity, 0) != CR_SUCCESS)
                    return null;

                return buffer.ToString();
            }
            catch
            {
                return null;
            }
        }

        public static bool IsStarted(string instanceId)
        {
            try
            {
                uint devInst;
                if (CM_Locate_DevNode(out devInst, instanceId, 0) != CR_SUCCESS)
                    return false;

                uint status;
                uint problem;
                if (CM_Get_DevNode_Status(out status, out problem, devInst, 0) != CR_SUCCESS)
                    return false;

                return (status & DN_STARTED) != 0 && (status & DN_HAS_PROBLEM) == 0;
            }
            catch
            {
                return false;
            }
        }
    }
}
