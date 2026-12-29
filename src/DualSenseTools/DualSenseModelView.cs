using System.IO;
using System.Numerics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using SharpGLTF.Schema2;
using Wujek_Dualsense_API;
using NVector3 = System.Numerics.Vector3;
using WpfMaterial = System.Windows.Media.Media3D.Material;

namespace DualSenseTools;

public sealed record ControllerPalette(string Id, string Name, Color Shell, Color Center, Color Buttons, Color Accent, Color Stick);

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
    private readonly ModelVisual3D _visual;
    private readonly Model3DGroup _scene;
    private readonly AxisAngleRotation3D _yaw = new(new Vector3D(0, 1, 0), -18);
    private readonly AxisAngleRotation3D _pitch = new(new Vector3D(1, 0, 0), -12);
    private readonly List<GeometryModel3D> _modelParts = new();
    private readonly List<GeometryModel3D> _faceIndicators = new();
    private GeometryModel3D? _dpadIndicator, _leftStickCap, _rightStickCap, _leftTrigger, _rightTrigger;
    private TranslateTransform3D? _leftStickTransform, _rightStickTransform;
    private WpfMaterial _activeMaterial = MakeMaterial(Color.FromRgb(100,165,255));
    private WpfMaterial _inactiveMaterial = MakeMaterial(Color.FromRgb(34,39,48));
    private ControllerPalette _palette = ControllerPalettes.All[0];
    private Point _lastPoint;
    private bool _dragging, _rendering;
    private double _manualYaw = -18, _manualPitch = -12;
    private double _sensorRoll, _sensorPitch;
    private double _targetLeftX, _targetLeftY, _targetRightX, _targetRightY;
    private DateTime _lastFrame = DateTime.UtcNow;

    public DualSenseModelView()
    {
        ClipToBounds = true;
        _viewport = new Viewport3D
        {
            ClipToBounds = true,
            Camera = new PerspectiveCamera(new Point3D(0, 0, 6.4), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 40)
        };
        _scene = new Model3DGroup();
        _scene.Children.Add(new AmbientLight(Color.FromRgb(120,126,145)));
        _scene.Children.Add(new DirectionalLight(Colors.White, new Vector3D(-1,-2,-3)));
        _scene.Children.Add(new DirectionalLight(Color.FromRgb(115,150,210), new Vector3D(1,1,2)));
        _visual = new ModelVisual3D { Content = _scene };
        var rotation = new Transform3DGroup();
        rotation.Children.Add(new RotateTransform3D(_pitch));
        rotation.Children.Add(new RotateTransform3D(_yaw));
        _visual.Transform = rotation;
        _viewport.Children.Add(_visual);
        Content = _viewport;
        Loaded += (_, _) => StartRendering();
        Unloaded += (_, _) => StopRendering();
        MouseLeftButtonDown += OnMouseDown;
        MouseLeftButtonUp += OnMouseUp;
        MouseMove += OnMouseMove;
        if (!TryLoadGlb()) BuildFallbackModel();
        ApplyPalette(_palette);
    }

    private bool TryLoadGlb()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "assets", "models", "dualsense.glb");
            if (!File.Exists(path)) return false;
            var gltf = ModelRoot.Load(path);
            var parts = new List<(NVector3[] Vertices, uint[] Indices, int MeshIndex)>();
            var min = new NVector3(float.MaxValue);
            var max = new NVector3(float.MinValue);
            var meshIndex = 0;
            foreach (var logicalMesh in gltf.LogicalMeshes)
            {
                foreach (var primitive in logicalMesh.Primitives)
                {
                    var accessor = primitive.GetVertexAccessor("POSITION");
                    if (accessor is null) continue;
                    var source = accessor.AsVector3Array();
                    var vertices = new NVector3[source.Count];
                    for (var i = 0; i < source.Count; i++)
                    {
                        vertices[i] = source[i];
                        min = NVector3.Min(min, vertices[i]);
                        max = NVector3.Max(max, vertices[i]);
                    }
                    var sourceIndices = primitive.GetIndices();
                    var indices = sourceIndices is null
                        ? Enumerable.Range(0, vertices.Length).Select(i => (uint)i).ToArray()
                        : sourceIndices.ToArray();
                    parts.Add((vertices, indices, meshIndex));
                }
                meshIndex++;
            }
            if (parts.Count == 0) return false;

            var extent = max - min;
            var denominator = Math.Max(extent.X, extent.Z);
            var scale = 3.25f / denominator;
            var center = (min + max) * .5f;
            foreach (var part in parts)
            {
                var mesh = new MeshGeometry3D();
                foreach (var p in part.Vertices)
                    mesh.Positions.Add(new Point3D((p.X-center.X)*scale, (p.Z-center.Z)*scale, (p.Y-center.Y)*scale));
                for (var i = 0; i + 2 < part.Indices.Length; i += 3)
                {
                    mesh.TriangleIndices.Add((int)part.Indices[i]);
                    mesh.TriangleIndices.Add((int)part.Indices[i+2]);
                    mesh.TriangleIndices.Add((int)part.Indices[i+1]);
                }
                var material = part.MeshIndex switch
                {
                    0 => MakeMaterial(_palette.Shell),
                    1 => MakeMaterial(_palette.Center),
                    _ => MakeMaterial(_palette.Buttons)
                };
                var geometry = new GeometryModel3D(mesh, material) { BackMaterial = material };
                _scene.Children.Add(geometry);
                _modelParts.Add(geometry);
            }
            AddLiveIndicators(3.25 * extent.X / denominator, 3.25 * extent.Z / denominator, 3.25 * (max.Y-center.Y) / denominator);
            return true;
        }
        catch
        {
            _modelParts.Clear();
            while (_scene.Children.Count > 3) _scene.Children.RemoveAt(_scene.Children.Count-1);
            return false;
        }
    }

    private void AddLiveIndicators(double width, double height, double frontZ)
    {
        var z = frontZ + .035;
        var radius = width * .018;
        _faceIndicators.Clear();
        _faceIndicators.Add(AddSphere(new Point3D(width*.285,height*.18,z),new Vector3D(radius,radius,radius*.45),_inactiveMaterial));
        _faceIndicators.Add(AddSphere(new Point3D(width*.335,height*.06,z),new Vector3D(radius,radius,radius*.45),_inactiveMaterial));
        _faceIndicators.Add(AddSphere(new Point3D(width*.235,height*.06,z),new Vector3D(radius,radius,radius*.45),_inactiveMaterial));
        _faceIndicators.Add(AddSphere(new Point3D(width*.285,-height*.06,z),new Vector3D(radius,radius,radius*.45),_inactiveMaterial));
        _dpadIndicator = AddSphere(new Point3D(-width*.285,height*.06,z),new Vector3D(radius*1.5,radius*1.5,radius*.45),_inactiveMaterial);
        _leftStickTransform = new TranslateTransform3D();
        _rightStickTransform = new TranslateTransform3D();
        _leftStickCap = AddSphere(new Point3D(-width*.145,-height*.18,z),new Vector3D(radius*2.25,radius*2.25,radius*.55),_inactiveMaterial);
        _rightStickCap = AddSphere(new Point3D(width*.145,-height*.18,z),new Vector3D(radius*2.25,radius*2.25,radius*.55),_inactiveMaterial);
        _leftStickCap.Transform = _leftStickTransform;
        _rightStickCap.Transform = _rightStickTransform;
        _leftTrigger = AddSphere(new Point3D(-width*.30,height*.39,z),new Vector3D(radius*1.7,radius*.6,radius*.45),_inactiveMaterial);
        _rightTrigger = AddSphere(new Point3D(width*.30,height*.39,z),new Vector3D(radius*1.7,radius*.6,radius*.45),_inactiveMaterial);
    }

    private void BuildFallbackModel()
    {
        AddSphere(new Point3D(0,0,0),new Vector3D(1.45,.55,.28),MakeMaterial(_palette.Shell));
    }

    public void ApplyPalette(ControllerPalette palette)
    {
        _palette = palette;
        _activeMaterial = MakeMaterial(palette.Accent);
        _inactiveMaterial = MakeMaterial(palette.Buttons);
        for (var i = 0; i < _modelParts.Count; i++)
        {
            var material = (i % 3) switch
            {
                0 => MakeMaterial(palette.Shell),
                1 => MakeMaterial(palette.Center),
                _ => MakeMaterial(palette.Buttons)
            };
            _modelParts[i].Material = material;
            _modelParts[i].BackMaterial = material;
        }
        foreach (var item in _faceIndicators) item.Material = _inactiveMaterial;
        if (_dpadIndicator is not null) _dpadIndicator.Material = _inactiveMaterial;
        if (_leftStickCap is not null) _leftStickCap.Material = _inactiveMaterial;
        if (_rightStickCap is not null) _rightStickCap.Material = _inactiveMaterial;
        if (_leftTrigger is not null) _leftTrigger.Material = _inactiveMaterial;
        if (_rightTrigger is not null) _rightTrigger.Material = _inactiveMaterial;
    }

    public void SetControllerState(State state)
    {
        bool[] face = { state.triangle, state.circle, state.square, state.cross };
        for (var i = 0; i < _faceIndicators.Count && i < face.Length; i++)
            _faceIndicators[i].Material = face[i] ? _activeMaterial : _inactiveMaterial;
        if (_dpadIndicator is not null)
            _dpadIndicator.Material = state.DpadUp || state.DpadDown || state.DpadLeft || state.DpadRight ? _activeMaterial : _inactiveMaterial;
        if (_leftStickCap is not null)
            _leftStickCap.Material = state.L3 || Math.Abs(state.LX-128)>5 || Math.Abs(state.LY-128)>5 ? _activeMaterial : _inactiveMaterial;
        if (_rightStickCap is not null)
            _rightStickCap.Material = state.R3 || Math.Abs(state.RX-128)>5 || Math.Abs(state.RY-128)>5 ? _activeMaterial : _inactiveMaterial;
        if (_leftTrigger is not null) _leftTrigger.Material = state.L1 || state.L2>20 ? _activeMaterial : _inactiveMaterial;
        if (_rightTrigger is not null) _rightTrigger.Material = state.R1 || state.R2>20 ? _activeMaterial : _inactiveMaterial;

        _targetLeftX = Math.Clamp((state.LX-128)/127.0,-1,1)*.11;
        _targetLeftY = -Math.Clamp((state.LY-128)/127.0,-1,1)*.11;
        _targetRightX = Math.Clamp((state.RX-128)/127.0,-1,1)*.11;
        _targetRightY = -Math.Clamp((state.RY-128)/127.0,-1,1)*.11;
        var ax = ReadNumber(state.accelerometer,"X");
        var ay = ReadNumber(state.accelerometer,"Y");
        var az = ReadNumber(state.accelerometer,"Z");
        if (Math.Abs(ax)+Math.Abs(ay)+Math.Abs(az)>.001)
        {
            _sensorPitch = Math.Clamp(-Math.Atan2(ax,Math.Sqrt(ay*ay+az*az))*180/Math.PI*.65,-22,22);
            _sensorRoll = Math.Clamp(Math.Atan2(ay,az)*180/Math.PI*.65,-22,22);
        }
    }

    private static double ReadNumber(object source, params string[] names)
    {
        foreach (var name in names)
        {
            try
            {
                var type = source.GetType();
                var property = type.GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.IgnoreCase);
                var value = property?.GetValue(source) ?? type.GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.IgnoreCase)?.GetValue(source);
                if (value is not null) return Convert.ToDouble(value,System.Globalization.CultureInfo.InvariantCulture);
            }
            catch { }
        }
        return 0;
    }

    private void StartRendering()
    {
        if (_rendering) return;
        _rendering = true;
        _lastFrame = DateTime.UtcNow;
        CompositionTarget.Rendering += OnRendering;
    }
    private void StopRendering()
    {
        if (!_rendering) return;
        _rendering = false;
        CompositionTarget.Rendering -= OnRendering;
    }
    private void OnRendering(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        var dt = Math.Clamp((now-_lastFrame).TotalSeconds,0,.05);
        _lastFrame = now;
        var amount = 1-Math.Exp(-dt*13);
        _pitch.Angle += ((_manualPitch+_sensorPitch)-_pitch.Angle)*amount;
        _yaw.Angle += ((_manualYaw+_sensorRoll)-_yaw.Angle)*amount;
        if (_leftStickTransform is not null)
        {
            _leftStickTransform.OffsetX += (_targetLeftX-_leftStickTransform.OffsetX)*amount;
            _leftStickTransform.OffsetY += (_targetLeftY-_leftStickTransform.OffsetY)*amount;
        }
        if (_rightStickTransform is not null)
        {
            _rightStickTransform.OffsetX += (_targetRightX-_rightStickTransform.OffsetX)*amount;
            _rightStickTransform.OffsetY += (_targetRightY-_rightStickTransform.OffsetY)*amount;
        }
    }

    private GeometryModel3D AddSphere(Point3D center, Vector3D scale, WpfMaterial material)
    {
        const int slices=20, stacks=12;
        var mesh=new MeshGeometry3D();
        for(var y=0;y<=stacks;y++)
        {
            var phi=Math.PI*y/stacks;
            for(var x=0;x<=slices;x++)
            {
                var theta=2*Math.PI*x/slices;
                mesh.Positions.Add(new Point3D(center.X+scale.X*Math.Sin(phi)*Math.Cos(theta),
                    center.Y+scale.Y*Math.Cos(phi),center.Z+scale.Z*Math.Sin(phi)*Math.Sin(theta)));
            }
        }
        for(var y=0;y<stacks;y++)
            for(var x=0;x<slices;x++)
            {
                var a=y*(slices+1)+x; var b=a+slices+1;
                mesh.TriangleIndices.Add(a);mesh.TriangleIndices.Add(b);mesh.TriangleIndices.Add(a+1);
                mesh.TriangleIndices.Add(a+1);mesh.TriangleIndices.Add(b);mesh.TriangleIndices.Add(b+1);
            }
        var model=new GeometryModel3D(mesh,material){BackMaterial=material};
        _scene.Children.Add(model);
        return model;
    }

    private static WpfMaterial MakeMaterial(Color color)
    {
        var group=new MaterialGroup();
        group.Children.Add(new DiffuseMaterial(new SolidColorBrush(color)));
        group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(95,255,255,255)),38));
        return group;
    }

    private void OnMouseDown(object sender,MouseButtonEventArgs e)
    {
        _dragging=true;_lastPoint=e.GetPosition(this);CaptureMouse();
    }
    private void OnMouseUp(object sender,MouseButtonEventArgs e)
    {
        _dragging=false;ReleaseMouseCapture();
    }
    private void OnMouseMove(object sender,MouseEventArgs e)
    {
        if(!_dragging)return;
        var point=e.GetPosition(this);
        _manualYaw+=(point.X-_lastPoint.X)*.65;
        _manualPitch=Math.Clamp(_manualPitch+(point.Y-_lastPoint.Y)*.45,-48,48);
        _lastPoint=point;
    }
}
