using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Wujek_Dualsense_API;

namespace DualSenseTools;

public sealed record ControllerPalette(
    string Id, string Name, Color Shell, Color Center, Color Buttons, Color Accent, Color Stick);

public static class ControllerPalettes
{
    public static readonly IReadOnlyList<ControllerPalette> All = new[]
    {
        new ControllerPalette("classic", "Original White / Black", Color.FromRgb(232,235,239), Color.FromRgb(25,29,36), Color.FromRgb(34,39,48), Color.FromRgb(100,165,255), Color.FromRgb(28,32,40)),
        new ControllerPalette("white", "White", Color.FromRgb(242,244,246), Color.FromRgb(226,230,235), Color.FromRgb(55,61,70), Color.FromRgb(100,165,255), Color.FromRgb(55,61,70)),
        new ControllerPalette("midnight", "Midnight Black", Color.FromRgb(29,32,39), Color.FromRgb(12,14,19), Color.FromRgb(24,27,34), Color.FromRgb(93,143,224), Color.FromRgb(10,12,16)),
        new ControllerPalette("cosmic-red", "Cosmic Red", Color.FromRgb(151,35,48), Color.FromRgb(28,27,33), Color.FromRgb(37,34,41), Color.FromRgb(255,111,105), Color.FromRgb(28,27,33)),
        new ControllerPalette("starlight-blue", "Starlight Blue", Color.FromRgb(103,145,192), Color.FromRgb(28,34,44), Color.FromRgb(37,43,54), Color.FromRgb(133,190,255), Color.FromRgb(28,34,44)),
        new ControllerPalette("nova-pink", "Nova Pink", Color.FromRgb(220,139,160), Color.FromRgb(40,31,40), Color.FromRgb(50,39,49), Color.FromRgb(255,164,203), Color.FromRgb(40,31,40)),
        new ControllerPalette("galactic-purple", "Galactic Purple", Color.FromRgb(106,77,139), Color.FromRgb(28,25,38), Color.FromRgb(38,33,49), Color.FromRgb(184,145,255), Color.FromRgb(28,25,38)),
        new ControllerPalette("cobalt-blue", "Cobalt Blue", Color.FromRgb(35,78,157), Color.FromRgb(20,25,37), Color.FromRgb(31,37,52), Color.FromRgb(90,150,255), Color.FromRgb(20,25,37)),
        new ControllerPalette("volcanic-red", "Volcanic Red", Color.FromRgb(96,28,35), Color.FromRgb(20,21,26), Color.FromRgb(33,30,35), Color.FromRgb(232,81,75), Color.FromRgb(20,21,26)),
        new ControllerPalette("sterling-silver", "Sterling Silver", Color.FromRgb(159,166,175), Color.FromRgb(38,42,49), Color.FromRgb(54,59,68), Color.FromRgb(190,205,222), Color.FromRgb(38,42,49)),
        new ControllerPalette("gray-camouflage", "Gray Camouflage", Color.FromRgb(112,119,119), Color.FromRgb(32,38,40), Color.FromRgb(49,56,57), Color.FromRgb(157,181,174), Color.FromRgb(32,38,40)),
        new ControllerPalette("chroma-teal", "Chroma Teal", Color.FromRgb(42,143,146), Color.FromRgb(21,34,40), Color.FromRgb(34,52,58), Color.FromRgb(97,231,218), Color.FromRgb(21,34,40)),
        new ControllerPalette("chroma-pearl", "Chroma Pearl", Color.FromRgb(205,199,219), Color.FromRgb(47,43,58), Color.FromRgb(62,56,74), Color.FromRgb(215,187,255), Color.FromRgb(47,43,58)),
        new ControllerPalette("chroma-indigo", "Chroma Indigo", Color.FromRgb(66,70,139), Color.FromRgb(24,25,47), Color.FromRgb(39,39,69), Color.FromRgb(151,147,255), Color.FromRgb(24,25,47))
    };

    public static ControllerPalette Get(string? id) => All.FirstOrDefault(p => p.Id == id) ?? All[0];
    public static string LoadSelected()
    {
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DualSenseTools", "controller-color.txt");
            return File.Exists(path) ? File.ReadAllText(path).Trim() : "classic";
        }
        catch { return "classic"; }
    }
    public static void SaveSelected(string id)
    {
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DualSenseTools");
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, "controller-color.txt"), id);
        }
        catch { }
    }
}

public sealed class DualSenseModelView : UserControl
{
    private readonly Viewport3D _viewport;
    private readonly ModelVisual3D _modelVisual;
    private readonly AxisAngleRotation3D _yaw = new(new Vector3D(0, 1, 0), -18);
    private readonly AxisAngleRotation3D _pitch = new(new Vector3D(1, 0, 0), -12);
    private Point _lastPoint;
    private bool _dragging;
    private ControllerPalette _palette = ControllerPalettes.All[0];
    private readonly List<GeometryModel3D> _faceButtons = new();
    private readonly List<GeometryModel3D> _dpad = new();
    private GeometryModel3D? _leftStickCap, _rightStickCap, _leftShoulder, _rightShoulder;
    private Material? _activeMaterial, _inactiveMaterial, _shellMaterial;

    public DualSenseModelView()
    {
        ClipToBounds = true;
        _viewport = new Viewport3D { ClipToBounds = true, Camera = new PerspectiveCamera(new Point3D(0, 0, 5.6), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 42) };
        var root = new Model3DGroup();
        root.Children.Add(new AmbientLight(Color.FromRgb(110, 116, 130)));
        root.Children.Add(new DirectionalLight(Colors.White, new Vector3D(-1, -2, -3)));
        root.Children.Add(new DirectionalLight(Color.FromRgb(115, 145, 190), new Vector3D(1, 1, 2)));
        _modelVisual = new ModelVisual3D { Content = root };
        var transforms = new Transform3DGroup();
        transforms.Children.Add(new RotateTransform3D(_pitch));
        transforms.Children.Add(new RotateTransform3D(_yaw));
        _modelVisual.Transform = transforms;
        _viewport.Children.Add(_modelVisual);
        Content = _viewport;
        MouseLeftButtonDown += OnMouseDown;
        MouseLeftButtonUp += OnMouseUp;
        MouseMove += OnMouseMove;
        ApplyPalette(_palette);
    }

    public void ApplyPalette(ControllerPalette palette)
    {
        _palette = palette;
        var root = (Model3DGroup)_modelVisual.Content;
        while (root.Children.Count > 3) root.Children.RemoveAt(root.Children.Count - 1);
        var shell = Material(palette.Shell);
        var center = Material(palette.Center);
        var buttons = Material(palette.Buttons);
        var accent = Material(palette.Accent);
        var stick = Material(palette.Stick);
        _activeMaterial = Material(palette.Accent);
        _inactiveMaterial = Material(palette.Buttons);
        _shellMaterial = shell;
        _faceButtons.Clear(); _dpad.Clear();

        AddSphere(root, new Point3D(0, -0.02, 0), new Vector3D(1.48, .55, .28), shell);
        AddSphere(root, new Point3D(-1.02, -.49, -.02), new Vector3D(.43, .73, .26), shell);
        AddSphere(root, new Point3D(1.02, -.49, -.02), new Vector3D(.43, .73, .26), shell);
        AddBox(root, new Point3D(0, .22, .245), new Vector3D(.72, .43, .035), center);
        _leftShoulder = AddBox(root, new Point3D(-.99, .56, .02), new Vector3D(.68, .14, .28), shell);
        _rightShoulder = AddBox(root, new Point3D(.99, .56, .02), new Vector3D(.68, .14, .28), shell);
        // D-pad
        _dpad.Add(AddBox(root, new Point3D(-.91, .03, .255), new Vector3D(.13, .43, .07), buttons));
        _dpad.Add(AddBox(root, new Point3D(-.91, .03, .26), new Vector3D(.43, .13, .075), buttons));
        // Face buttons
        _faceButtons.Add(AddSphere(root, new Point3D(.91, .25, .26), new Vector3D(.105,.105,.055), buttons)); // triangle\n        _faceButtons.Add(AddSphere(root, new Point3D(1.12, .04, .26), new Vector3D(.105,.105,.055), buttons)); // circle\n        _faceButtons.Add(AddSphere(root, new Point3D(.70, .04, .26), new Vector3D(.105,.105,.055), buttons)); // square\n        _faceButtons.Add(AddSphere(root, new Point3D(.91, -.17, .26), new Vector3D(.105,.105,.055), buttons)); // cross
        // Analog sticks and caps
        AddCylinder(root, new Point3D(-.43, -.31, .27), .16, .15, stick);
        AddCylinder(root, new Point3D(.43, -.31, .27), .16, .15, stick);
        _leftStickCap = AddSphere(root, new Point3D(-.43, -.31, .37), new Vector3D(.16,.16,.07), buttons);
        _rightStickCap = AddSphere(root, new Point3D(.43, -.31, .37), new Vector3D(.16,.16,.07), buttons);
        AddSphere(root, new Point3D(0, -.02, .30), new Vector3D(.09,.07,.035), accent);
        AddBox(root, new Point3D(0, .55, .10), new Vector3D(.55,.08,.18), center);
        InvalidateVisual();
    }

    private static Material Material(Color c) => new DiffuseMaterial(new SolidColorBrush(c));
    private static GeometryModel3D AddSphere(Model3DGroup group, Point3D center, Vector3D scale, Material material)
    {
        const int slices = 24, stacks = 14;
        var mesh = new MeshGeometry3D();
        for (int y = 0; y <= stacks; y++)
        {
            double phi = Math.PI * y / stacks;
            for (int x = 0; x <= slices; x++)
            {
                double theta = 2 * Math.PI * x / slices;
                mesh.Positions.Add(new Point3D(center.X + scale.X * Math.Sin(phi) * Math.Cos(theta),
                    center.Y + scale.Y * Math.Cos(phi), center.Z + scale.Z * Math.Sin(phi) * Math.Sin(theta)));
            }
        }
        for (int y = 0; y < stacks; y++)
            for (int x = 0; x < slices; x++)
            {
                int a = y * (slices + 1) + x, b = a + slices + 1;
                mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(a + 1);
                mesh.TriangleIndices.Add(a + 1); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 1);
            }
        var model = new GeometryModel3D(mesh, material);
        group.Children.Add(model);
        return model;
    }

    private static GeometryModel3D AddBox(Model3DGroup group, Point3D c, Vector3D s, Material material)
    {
        var p = new[]
        {
            new Point3D(c.X-s.X/2,c.Y-s.Y/2,c.Z-s.Z/2), new Point3D(c.X+s.X/2,c.Y-s.Y/2,c.Z-s.Z/2),
            new Point3D(c.X+s.X/2,c.Y+s.Y/2,c.Z-s.Z/2), new Point3D(c.X-s.X/2,c.Y+s.Y/2,c.Z-s.Z/2),
            new Point3D(c.X-s.X/2,c.Y-s.Y/2,c.Z+s.Z/2), new Point3D(c.X+s.X/2,c.Y-s.Y/2,c.Z+s.Z/2),
            new Point3D(c.X+s.X/2,c.Y+s.Y/2,c.Z+s.Z/2), new Point3D(c.X-s.X/2,c.Y+s.Y/2,c.Z+s.Z/2)
        };
        var mesh = new MeshGeometry3D();
        foreach (var point in p) mesh.Positions.Add(point);
        int[] faces = {0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,3,7,6,3,6,2,0,4,7,0,7,3,1,2,6,1,6,5};
        foreach (var index in faces) mesh.TriangleIndices.Add(index);
        var model = new GeometryModel3D(mesh, material);
        group.Children.Add(model);
        return model;
    }

    private static void AddCylinder(Model3DGroup group, Point3D c, double radius, double height, Material material)
    {
        const int segments = 24;
        var mesh = new MeshGeometry3D();
        for (int i = 0; i < segments; i++)
        {
            double a = 2 * Math.PI * i / segments;
            mesh.Positions.Add(new Point3D(c.X + Math.Cos(a)*radius, c.Y + Math.Sin(a)*radius, c.Z-height/2));
            mesh.Positions.Add(new Point3D(c.X + Math.Cos(a)*radius, c.Y + Math.Sin(a)*radius, c.Z+height/2));
        }
        for (int i = 0; i < segments; i++)
        {
            int n = (i+1)%segments, a=i*2, b=n*2;
            mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(a+1);
            mesh.TriangleIndices.Add(a+1); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b+1);
        }
        group.Children.Add(new GeometryModel3D(mesh, material));
    }

    public void SetControllerState(State state)
    {
        if (_activeMaterial is null || _inactiveMaterial is null) return;
        bool[] face = { state.triangle, state.circle, state.square, state.cross };
        for (int i = 0; i < _faceButtons.Count; i++)
            _faceButtons[i].Material = face[i] ? _activeMaterial : _inactiveMaterial;
        bool dpadActive = state.DpadUp || state.DpadDown || state.DpadLeft || state.DpadRight;
        foreach (var part in _dpad) part.Material = dpadActive ? _activeMaterial : _inactiveMaterial;
        if (_leftStickCap is not null) _leftStickCap.Material = state.L3 ? _activeMaterial : _inactiveMaterial;
        if (_rightStickCap is not null) _rightStickCap.Material = state.R3 ? _activeMaterial : _inactiveMaterial;
        if (_leftShoulder is not null) _leftShoulder.Material = state.L1 || state.L2 > 20 ? _activeMaterial : _shellMaterial!;
        if (_rightShoulder is not null) _rightShoulder.Material = state.R1 || state.R2 > 20 ? _activeMaterial : Material(_palette.Shell);
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true; _lastPoint = e.GetPosition(this); CaptureMouse();
    }
    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        _dragging = false; ReleaseMouseCapture();
    }
    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        var p = e.GetPosition(this);
        _yaw.Angle += (p.X - _lastPoint.X) * .8;
        _pitch.Angle = Math.Clamp(_pitch.Angle + (p.Y - _lastPoint.Y) * .6, -65, 65);
        _lastPoint = p;
    }
}
