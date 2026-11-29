using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Net;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;

namespace TacticalHUD;

[Activity(
    Label = "Tactical HUD",
    MainLauncher = true,
    Exported = true,
    Theme = "@android:style/Theme.Material.Light.NoActionBar")]
public class MainActivity : Activity
{
    const int OverlayRequest = 4102;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        var root = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical
        };
        root.SetPadding(32, 48, 32, 32);
        root.SetBackgroundColor(Color.Rgb(7, 13, 23));

        var title = new TextView(this)
        {
            Text = "TACTICAL HUD",
            TextSize = 26,
            Gravity = GravityFlags.Center
        };
        title.SetTextColor(Color.Rgb(45, 198, 255));
        root.AddView(title, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 100));

        var description = new TextView(this)
        {
            Text = "Standalone floating radar demonstration\nAll contacts are simulated.",
            TextSize = 15,
            Gravity = GravityFlags.Center,
        };
        description.SetTextColor(Color.White);
        root.AddView(description, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 110));

        var start = new Button(this) { Text = "START FLOATING HUD" };
        start.Click += (_, _) => StartHud();
        root.AddView(start, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 64));

        var stop = new Button(this) { Text = "STOP FLOATING HUD" };
        stop.Click += (_, _) =>
        {
            StopService(new Intent(this, typeof(OverlayService)));
            Toast.MakeText(this, "HUD stopped", ToastLength.Short)?.Show();
        };
        root.AddView(stop, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 64));

        SetContentView(root);
    }

    void StartHud()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.M &&
            !Settings.CanDrawOverlays(this))
        {
            var intent = new Intent(Settings.ActionManageOverlayPermission);
            intent.SetData(Android.Net.Uri.Parse("package:" + PackageName));
            StartActivityForResult(intent, OverlayRequest);
            return;
        }

        StartService(new Intent(this, typeof(OverlayService)));
        Toast.MakeText(this, "Floating HUD started", ToastLength.Short)?.Show();
    }

    protected override void OnActivityResult(
        int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);

        if (requestCode == OverlayRequest)
        {
            if (Build.VERSION.SdkInt < BuildVersionCodes.M ||
                Settings.CanDrawOverlays(this))
            {
                StartService(new Intent(this, typeof(OverlayService)));
            }
            else
            {
                Toast.MakeText(this,
                    "Overlay permission was not granted",
                    ToastLength.Long)?.Show();
            }
        }
    }
}

[Service(Exported = false)]
public class OverlayService : Service
{
    IWindowManager? windowManager;
    View? overlay;
    WindowManagerLayoutParams? layoutParams;

    public override IBinder? OnBind(Intent? intent) => null;

    public override void OnCreate()
    {
        base.OnCreate();

        if (Build.VERSION.SdkInt >= BuildVersionCodes.M &&
            !Settings.CanDrawOverlays(this))
        {
            StopSelf();
            return;
        }

        windowManager = GetSystemService(WindowService) as IWindowManager;
        if (windowManager is null)
        {
            StopSelf();
            return;
        }

        overlay = new RadarOverlayView(this, MoveOverlay, StopSelf);

        int width = Dp(292);
        int height = Dp(330);

        layoutParams = new WindowManagerLayoutParams(
            width,
            height,
            Build.VERSION.SdkInt >= BuildVersionCodes.O
                ? WindowManagerTypes.ApplicationOverlay
                : WindowManagerTypes.Phone,
            WindowManagerFlags.NotFocusable |
            WindowManagerFlags.NotTouchModal |
            WindowManagerFlags.LayoutInScreen,
            Format.Translucent)
        {
            Gravity = GravityFlags.Top | GravityFlags.Start,
            X = Dp(16),
            Y = Dp(100)
        };

        try
        {
            windowManager.AddView(overlay, layoutParams);
        }
        catch
        {
            StopSelf();
        }
    }

    void MoveOverlay(float dx, float dy)
    {
        if (overlay is null || layoutParams is null || windowManager is null)
            return;

        layoutParams.X += (int)dx;
        layoutParams.Y += (int)dy;

        try { windowManager.UpdateViewLayout(overlay, layoutParams); }
        catch { /* Window may already have been removed. */ }
    }

    int Dp(float value) =>
        (int)(value * Resources!.DisplayMetrics!.Density + 0.5f);

    public override void OnDestroy()
    {
        if (overlay is not null && windowManager is not null)
        {
            try { windowManager.RemoveView(overlay); }
            catch { /* Already detached. */ }
        }

        overlay = null;
        base.OnDestroy();
    }
}

public sealed class RadarOverlayView : View
{
    readonly Paint paint = new(PaintFlags.AntiAlias);
    readonly Random random = new();
    readonly Action<float, float> moveWindow;
    readonly Action closeWindow;

    readonly List<Contact> contacts = new();
    bool paused;
    bool dragging;
    float downX, downY, lastRawX, lastRawY;
    long lastUpdate;

    const int Cyan = unchecked((int)0xFF27C8FF);
    const int Red = unchecked((int)0xFFFF5368);
    const int White = unchecked((int)0xFFEAF7FF);
    const int Muted = unchecked((int)0xFF86A9C2);

    sealed class Contact
    {
        public float X, Y, VX, VY;
        public int Team;
    }

    public RadarOverlayView(
        Context context,
        Action<float, float> move,
        Action close) : base(context)
    {
        moveWindow = move;
        closeWindow = close;

        for (int i = 0; i < 7; i++)
        {
            contacts.Add(new Contact
            {
                X = 0.15f + (float)random.NextDouble() * 0.7f,
                Y = 0.15f + (float)random.NextDouble() * 0.7f,
                VX = ((float)random.NextDouble() - 0.5f) * 0.003f,
                VY = ((float)random.NextDouble() - 0.5f) * 0.003f,
                Team = i % 2
            });
        }

        SetLayerType(LayerType.Hardware, null);
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);

        float d = Resources!.DisplayMetrics!.Density;
        float w = Width;
        float h = Height;

        paint.SetStyle(Paint.Style.Fill);
        paint.Color = Color.Argb(244, 5, 12, 23);
        canvas.DrawRoundRect(new RectF(0, 0, w, h), 18*d, 18*d, paint);

        paint.SetStyle(Paint.Style.Stroke);
        paint.StrokeWidth = 1.5f*d;
        paint.Color = Color.Rgb(20, 130, 190);
        canvas.DrawRoundRect(new RectF(1*d, 1*d, w-1*d, h-1*d),
            18*d, 18*d, paint);

        // Header
        paint.SetStyle(Paint.Style.Fill);
        paint.Color = Color.Rgb(10, 29, 48);
        canvas.DrawRoundRect(new RectF(2*d, 2*d, w-2*d, 52*d),
            16*d, 16*d, paint);

        DrawText(canvas, "TACTICAL RADAR", 14*d, 32*d, Cyan, 14*d, true);
        DrawText(canvas, "SIM", w-76*d, 31*d, Muted, 10*d, true);

        // Close button
        paint.Color = Color.Rgb(90, 28, 43);
        canvas.DrawRoundRect(new RectF(w-39*d, 10*d, w-10*d, 39*d),
            7*d, 7*d, paint);
        DrawText(canvas, "X", w-30*d, 30*d, White, 14*d, true);

        // Radar area
        float left = 18*d, top = 66*d;
        float size = Math.Min(w-36*d, 220*d);
        var bounds = new RectF(left, top, left+size, top+size);

        paint.Color = Color.Rgb(7, 24, 34);
        paint.SetStyle(Paint.Style.Fill);
        canvas.DrawRoundRect(bounds, 12*d, 12*d, paint);

        canvas.Save();
        canvas.ClipRect(bounds);

        float cx = bounds.CenterX();
        float cy = bounds.CenterY();
        float radius = size * 0.43f;

        paint.SetStyle(Paint.Style.Stroke);
        paint.StrokeWidth = 1*d;
        paint.Color = Color.Argb(100, 28, 166, 190);

        for (int i = 1; i <= 3; i++)
            canvas.DrawCircle(cx, cy, radius*i/3f, paint);

        canvas.DrawLine(cx-radius, cy, cx+radius, cy, paint);
        canvas.DrawLine(cx, cy-radius, cx, cy+radius, paint);

        // Player / observer marker
        paint.SetStyle(Paint.Style.Fill);
        paint.Color = Color.Rgb(45, 220, 255);
        canvas.DrawCircle(cx, cy, 5*d, paint);

        UpdateContacts();
        foreach (var contact in contacts)
        {
            float px = bounds.Left + contact.X * size;
            float py = bounds.Top + contact.Y * size;
            paint.Color = contact.Team == 0
                ? Color.Rgb(255, 76, 99)
                : Color.Rgb(45, 195, 255);
            canvas.DrawCircle(px, py, 5*d, paint);
            paint.Color = Color.Argb(70, 255, 255, 255);
            canvas.DrawCircle(px, py, 9*d, paint);
        }

        canvas.Restore();

        DrawText(canvas, paused ? "SIMULATION PAUSED" : "SIMULATION ACTIVE",
            18*d, top+size+23*d, paused ? Muted : Cyan, 10*d, true);

        // Pause / resume button
        paint.SetStyle(Paint.Style.Fill);
        paint.Color = Color.Rgb(12, 48, 72);
        canvas.DrawRoundRect(
            new RectF(18*d, h-48*d, w-18*d, h-12*d),
            8*d, 8*d, paint);
        DrawText(canvas, paused ? "RESUME" : "PAUSE",
            w/2, h-25*d, White, 12*d, true);

        if (!paused) PostInvalidateDelayed(80);
    }

    void UpdateContacts()
    {
        if (paused) return;

        foreach (var c in contacts)
        {
            c.X += c.VX;
            c.Y += c.VY;

            if (c.X < 0.08f || c.X > 0.92f) c.VX *= -1;
            if (c.Y < 0.08f || c.Y > 0.92f) c.VY *= -1;

            c.X = Math.Clamp(c.X, 0.08f, 0.92f);
            c.Y = Math.Clamp(c.Y, 0.08f, 0.92f);
        }
    }

    void DrawText(Canvas canvas, string text, float x, float y,
        int color, float size, bool bold)
    {
        paint.SetStyle(Paint.Style.Fill);
        paint.Color = new Color(color);
        paint.TextSize = size;
        paint.SetTypeface(bold ? Typeface.Create("sans-serif", TypefaceStyle.Bold)
                               : Typeface.Create("sans-serif", TypefaceStyle.Normal));
        paint.TextAlign = Paint.Align.Left;

        if (text == "TACTICAL RADAR" || text == "SIM" ||
            text == "X" || text == "SIMULATION ACTIVE" ||
            text == "SIMULATION PAUSED")
        {
            if (text == "SIM") paint.TextAlign = Paint.Align.Left;
            if (text == "X") paint.TextAlign = Paint.Align.Center;
            if (text.StartsWith("SIMULATION")) paint.TextAlign = Paint.Align.Left;
        }
        if (text == "PAUSE" || text == "RESUME")
            paint.TextAlign = Paint.Align.Center;

        canvas.DrawText(text, x, y, paint);
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e is null) return false;
        float d = Resources!.DisplayMetrics!.Density;
        float x = e.GetX();
        float y = e.GetY();

        switch (e.Action)
        {
            case MotionEventActions.Down:
                downX = x;
                downY = y;
                lastRawX = e.GetRawX(0);
                lastRawY = e.GetRawY(0);
                dragging = y < 52*d;
                return true;

            case MotionEventActions.Move:
                if (dragging)
                {
                    float rawX = e.GetRawX(0);
                    float rawY = e.GetRawY(0);
                    moveWindow(rawX - lastRawX, rawY - lastRawY);
                    lastRawX = rawX;
                    lastRawY = rawY;
                }
                return true;

            case MotionEventActions.Up:
                if (dragging)
                {
                    dragging = false;
                    return true;
                }

                float w = Width;
                float h = Height;

                if (y < 48*d && x > w-48*d)
                {
                    closeWindow();
                    return true;
                }

                if (y > h-55*d)
                {
                    paused = !paused;
                    Invalidate();
                    return true;
                }
                return true;
        }

        return true;
    }
}
