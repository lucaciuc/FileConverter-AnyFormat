// <copyright file="AssimpLibrary.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
    using System.ComponentModel;
    using System.IO;
    using System.Runtime.InteropServices;
    using System.Text;

    /// <summary>
    /// Converts 3D models with the C API of Assimp.
    /// </summary>
    public static class AssimpLibrary
    {
        private const string LibraryName = "assimp-vc143-mt.dll";

        // JoinIdenticalVertices, Triangulate and SortByPrimitiveType.
        private const uint ImportFlags = 0x2 | 0x8 | 0x8000;

        public static void ConvertFile(string inputFilePath, string outputFilePath, string outputFormatId)
        {
            // Once the library is loaded from the tools folder, the imports below find it by its name.
            if (AssimpLibrary.LoadLibrary(Path.Combine(RecipeBook.ToolsDirectory, "assimp", AssimpLibrary.LibraryName)) == IntPtr.Zero)
            {
                throw new Win32Exception();
            }

            IntPtr scene = AssimpLibrary.aiImportFile(AssimpLibrary.ToUtf8(inputFilePath), AssimpLibrary.ImportFlags);
            if (scene == IntPtr.Zero)
            {
                throw new Exception(AssimpLibrary.GetError());
            }

            try
            {
                if (AssimpLibrary.aiExportScene(scene, AssimpLibrary.ToUtf8(outputFormatId), AssimpLibrary.ToUtf8(outputFilePath), 0) != 0)
                {
                    throw new Exception(AssimpLibrary.GetError());
                }
            }
            finally
            {
                AssimpLibrary.aiReleaseImport(scene);
            }
        }

        private static byte[] ToUtf8(string text) => Encoding.UTF8.GetBytes(text + '\0');

        private static string GetError() => "Assimp: " + Marshal.PtrToStringAnsi(AssimpLibrary.aiGetErrorString());

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr aiImportFile(byte[] path, uint flags);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int aiExportScene(IntPtr scene, byte[] formatId, byte[] path, uint preprocessing);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void aiReleaseImport(IntPtr scene);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr aiGetErrorString();
    }
}
