// <copyright file="Model3D.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Runtime.ExceptionServices;
    using System.Threading;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Media;
    using System.Windows.Media.Imaging;
    using System.Windows.Media.Media3D;

    /// <summary>
    /// Converts 3D models to pictures and text, and pictures to 3D models.
    /// </summary>
    public static class Model3D
    {
        private const int PictureSize = 1200;
        private const double FieldOfView = 35;

        private const int MaximumReliefPoints = 200;
        private const float ReliefSize = 100;
        private const float ReliefBaseHeight = 1;
        private const float ReliefHeight = 6;

        // For most formats, the Y axis is the vertical one.
        private static readonly HashSet<string> FormatsWithVerticalZAxis = new HashSet<string> { ".stl", ".stp", ".3mf", ".amf", ".ply", ".off" };

        /// <summary>
        /// Draw a 3D model.
        /// </summary>
        /// <param name="inputFilePath">The 3D model.</param>
        /// <param name="outputFilePath">The png file.</param>
        /// <param name="workDirectory">The directory for the temporary files.</param>
        public static void ConvertToPicture(string inputFilePath, string outputFilePath, string workDirectory)
        {
            Point3DCollection points = Model3D.LoadTriangles(inputFilePath, workDirectory);
            bool isZAxisVertical = Model3D.FormatsWithVerticalZAxis.Contains(Path.GetExtension(inputFilePath).ToLowerInvariant());
            points.Freeze();

            // The controls can only be used in a single-threaded apartment.
            ExceptionDispatchInfo error = null;
            Thread thread = new Thread(() =>
            {
                try
                {
                    Model3D.Draw(points, isZAxisVertical, outputFilePath);
                }
                catch (Exception exception)
                {
                    error = ExceptionDispatchInfo.Capture(exception);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            error?.Throw();
        }

        /// <summary>
        /// Write the dimensions of a 3D model.
        /// </summary>
        /// <param name="inputFilePath">The 3D model.</param>
        /// <param name="outputFilePath">The text file.</param>
        /// <param name="workDirectory">The directory for the temporary files.</param>
        public static void ConvertToText(string inputFilePath, string outputFilePath, string workDirectory)
        {
            Point3DCollection points = Model3D.LoadTriangles(inputFilePath, workDirectory);
            Rect3D bounds = Model3D.GetBounds(points);
            double area = 0;
            double volume = 0;
            for (int index = 0; index < points.Count; index += 3)
            {
                Vector3D a = (Vector3D)points[index];
                Vector3D b = (Vector3D)points[index + 1];
                Vector3D c = (Vector3D)points[index + 2];
                area += Vector3D.CrossProduct(b - a, c - a).Length / 2;
                volume += Vector3D.DotProduct(a, Vector3D.CrossProduct(b, c)) / 6;
            }

            string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
            File.WriteAllLines(outputFilePath, new[]
            {
                $"3D model: {Path.GetFileNameWithoutExtension(inputFilePath)}",
                $"Triangles: {points.Count / 3}",
                $"Size: {Format(bounds.SizeX)} x {Format(bounds.SizeY)} x {Format(bounds.SizeZ)}",
                $"Surface area: {Format(area)}",
                $"Volume: {Format(Math.Abs(volume))}",
            });
        }

        /// <summary>
        /// Convert a picture to a plate on which the lightest pixels are the highest.
        /// </summary>
        /// <param name="inputFilePath">The picture.</param>
        /// <param name="outputFilePath">The stl file.</param>
        public static void ConvertPictureToRelief(string inputFilePath, string outputFilePath)
        {
            BitmapSource picture = BitmapFrame.Create(new Uri(inputFilePath), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            double scale = Math.Min(1, Model3D.MaximumReliefPoints / (double)Math.Max(picture.PixelWidth, picture.PixelHeight));
            picture = new FormatConvertedBitmap(new TransformedBitmap(picture, new ScaleTransform(scale, scale)), PixelFormats.Gray8, null, 0);
            byte[] pixels = new byte[picture.PixelWidth * picture.PixelHeight];
            picture.CopyPixels(pixels, picture.PixelWidth, 0);

            // A row or a column of pixels is not enough to make a surface.
            int width = Math.Max(2, picture.PixelWidth);
            int height = Math.Max(2, picture.PixelHeight);
            float pointSize = Model3D.ReliefSize / (Math.Max(width, height) - 1);

            float[] GetPoint(int x, int y, bool isOnTop)
            {
                int pixel = (Math.Min(y, picture.PixelHeight - 1) * picture.PixelWidth) + Math.Min(x, picture.PixelWidth - 1);
                return new[] { x * pointSize, (height - 1 - y) * pointSize, isOnTop ? Model3D.ReliefBaseHeight + (pixels[pixel] / 255f * Model3D.ReliefHeight) : 0 };
            }

            using (BinaryWriter writer = new BinaryWriter(File.Create(outputFilePath)))
            {
                void WriteTriangle(float[] a, float[] b, float[] c)
                {
                    Vector3D normal = Vector3D.CrossProduct(new Vector3D(b[0] - a[0], b[1] - a[1], b[2] - a[2]), new Vector3D(c[0] - a[0], c[1] - a[1], c[2] - a[2]));
                    normal.Normalize();
                    foreach (double value in new[] { normal.X, normal.Y, normal.Z }.Concat(a.Concat(b).Concat(c).Select(coordinate => (double)coordinate)))
                    {
                        writer.Write((float)value);
                    }

                    writer.Write((short)0);
                }

                void WriteQuad(float[] a, float[] b, float[] c, float[] d)
                {
                    WriteTriangle(a, b, c);
                    WriteTriangle(a, c, d);
                }

                writer.Write(new byte[80]);
                writer.Write((((width - 1) * (height - 1) * 2) + ((width - 1) * 2) + ((height - 1) * 2)) * 2);
                for (int y = 0; y < height - 1; y++)
                {
                    for (int x = 0; x < width - 1; x++)
                    {
                        WriteQuad(GetPoint(x, y + 1, true), GetPoint(x + 1, y + 1, true), GetPoint(x + 1, y, true), GetPoint(x, y, true));
                        WriteQuad(GetPoint(x, y, false), GetPoint(x + 1, y, false), GetPoint(x + 1, y + 1, false), GetPoint(x, y + 1, false));
                    }

                    WriteQuad(GetPoint(0, y, false), GetPoint(0, y + 1, false), GetPoint(0, y + 1, true), GetPoint(0, y, true));
                    WriteQuad(GetPoint(width - 1, y + 1, false), GetPoint(width - 1, y, false), GetPoint(width - 1, y, true), GetPoint(width - 1, y + 1, true));
                }

                for (int x = 0; x < width - 1; x++)
                {
                    WriteQuad(GetPoint(x, height - 1, false), GetPoint(x + 1, height - 1, false), GetPoint(x + 1, height - 1, true), GetPoint(x, height - 1, true));
                    WriteQuad(GetPoint(x + 1, 0, false), GetPoint(x, 0, false), GetPoint(x, 0, true), GetPoint(x + 1, 0, true));
                }
            }
        }

        private static Point3DCollection LoadTriangles(string inputFilePath, string workDirectory)
        {
            // Let Assimp read all the formats and gather the parts of the model in a simple one. Its stl exporter fails with some
            // very small models.
            string modelFilePath = Path.Combine(workDirectory, "triangles.obj");
            AssimpLibrary.ConvertFile(inputFilePath, modelFilePath, "objnomtl");

            List<Point3D> vertices = new List<Point3D>();
            Point3DCollection points = new Point3DCollection();
            foreach (string line in File.ReadLines(modelFilePath))
            {
                string[] values = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (values.Length >= 4 && values[0] == "v")
                {
                    double[] coordinates = values.Skip(1).Take(3).Select(value => double.Parse(value, CultureInfo.InvariantCulture)).ToArray();
                    vertices.Add(new Point3D(coordinates[0], coordinates[1], coordinates[2]));
                }
                else if (values.Length == 4 && values[0] == "f")
                {
                    // Each corner is vertex/texture/normal.
                    foreach (string corner in values.Skip(1))
                    {
                        points.Add(vertices[int.Parse(corner.Split('/')[0], CultureInfo.InvariantCulture) - 1]);
                    }
                }
            }

            if (points.Count == 0)
            {
                throw new Exception(Properties.Resources.ErrorEmptyInputFile);
            }

            return points;
        }

        private static Rect3D GetBounds(Point3DCollection points)
        {
            Point3D minimum = points[0];
            Point3D maximum = points[0];
            foreach (Point3D point in points)
            {
                minimum = new Point3D(Math.Min(minimum.X, point.X), Math.Min(minimum.Y, point.Y), Math.Min(minimum.Z, point.Z));
                maximum = new Point3D(Math.Max(maximum.X, point.X), Math.Max(maximum.Y, point.Y), Math.Max(maximum.Z, point.Z));
            }

            return new Rect3D(minimum, (Size3D)(maximum - minimum));
        }

        private static void Draw(Point3DCollection points, bool isZAxisVertical, string outputFilePath)
        {
            Rect3D bounds = Model3D.GetBounds(points);
            Vector3D diagonal = (Vector3D)bounds.Size;
            Point3D center = bounds.Location + (diagonal / 2);
            double distance = Math.Max(diagonal.Length, 1e-6) / 2 / Math.Sin(Model3D.FieldOfView / 2 * Math.PI / 180);

            // Look at the model from the front right, slightly from above.
            Vector3D up = isZAxisVertical ? new Vector3D(0, 0, 1) : new Vector3D(0, 1, 0);
            Vector3D direction = isZAxisVertical ? new Vector3D(0.6, -1, 0.55) : new Vector3D(0.6, 0.55, 1);
            direction.Normalize();

            Material material = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(0x8F, 0xB4, 0xD9)));
            Model3DGroup scene = new Model3DGroup();
            scene.Children.Add(new AmbientLight(Color.FromRgb(0x50, 0x50, 0x50)));
            scene.Children.Add(new DirectionalLight(Color.FromRgb(0xB0, 0xB0, 0xB0), -direction + (Vector3D.CrossProduct(up, direction) * 0.5) - (up * 0.5)));
            scene.Children.Add(new GeometryModel3D(new MeshGeometry3D { Positions = points }, material) { BackMaterial = material });

            Viewport3D viewport = new Viewport3D
            {
                Camera = new PerspectiveCamera(center + (direction * distance), -direction, up, Model3D.FieldOfView)
                {
                    NearPlaneDistance = distance / 100,
                    FarPlaneDistance = distance * 3,
                },
            };
            viewport.Children.Add(new ModelVisual3D { Content = scene });

            Border border = new Border { Background = Brushes.White, Child = viewport };
            Size size = new Size(Model3D.PictureSize, Model3D.PictureSize);
            border.Measure(size);
            border.Arrange(new Rect(size));
            border.UpdateLayout();

            RenderTargetBitmap bitmap = new RenderTargetBitmap(Model3D.PictureSize, Model3D.PictureSize, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(border);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream file = File.Create(outputFilePath))
            {
                encoder.Save(file);
            }
        }
    }
}
