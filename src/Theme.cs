using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace CleanerWindows
{
    public enum ThemeRole
    {
        Default,
        PrimaryButton,
        DangerButton,
        SecondaryButton,
        Surface,
        SurfaceAlt,
        ControlBorder,
        Divider,
        MutedText,
        HeadingText,
        WarningBanner,
        WarningText,
        ErrorBanner,
        ErrorText,
        MonoReadOnly
    }

    public sealed class ThemePalette
    {
        public bool IsDark { get; set; }
        public Color Background { get; set; }
        public Color Surface { get; set; }
        public Color SurfaceAlt { get; set; }
        public Color Border { get; set; }
        public Color ControlBorder { get; set; }
        public Color FocusBorder { get; set; }
        public Color Text { get; set; }
        public Color MutedText { get; set; }
        public Color Accent { get; set; }
        public Color AccentHover { get; set; }
        public Color AccentText { get; set; }
        public Color Danger { get; set; }
        public Color DangerHover { get; set; }
        public Color DangerText { get; set; }
        public Color WarningBackground { get; set; }
        public Color WarningText { get; set; }
        public Color WarningBorder { get; set; }
        public Color ErrorBackground { get; set; }
        public Color ErrorText { get; set; }
        public Color ErrorBorder { get; set; }
        public Color SelectionBackground { get; set; }
        public Color SelectionText { get; set; }
        public Color OrphanText { get; set; }
    }

    public static class Theme
    {
        private sealed class RoleBox
        {
            public ThemeRole Role;
        }

        private sealed class ControlStateBox
        {
            public ThemePalette Palette;
            public bool Hooked;
            public bool Focused;
        }

        private static readonly ConditionalWeakTable<Control, RoleBox> Roles = new ConditionalWeakTable<Control, RoleBox>();
        private static readonly ConditionalWeakTable<Control, ControlStateBox> ControlStates = new ConditionalWeakTable<Control, ControlStateBox>();

        public static readonly Font UiFont = new Font("Segoe UI", 9f, FontStyle.Regular);
        public static readonly Font UiBoldFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        public static readonly Font UiSubheadingFont = new Font("Segoe UI", 10f, FontStyle.Bold);
        public static readonly Font UiHeadingFont = new Font("Segoe UI", 12f, FontStyle.Bold);
        public static readonly Font MonoFont = new Font("Consolas", 9f, FontStyle.Regular);

        public static readonly ThemePalette Light = new ThemePalette
        {
            IsDark = false,
            Background = ColorTranslator.FromHtml("#F8FAFC"),
            Surface = ColorTranslator.FromHtml("#FFFFFF"),
            SurfaceAlt = ColorTranslator.FromHtml("#F1F5F9"),
            Border = ColorTranslator.FromHtml("#CBD5E1"),
            ControlBorder = ColorTranslator.FromHtml("#64748B"),
            FocusBorder = ColorTranslator.FromHtml("#0F52BA"),
            Text = ColorTranslator.FromHtml("#0F172A"),
            MutedText = ColorTranslator.FromHtml("#475569"),
            Accent = ColorTranslator.FromHtml("#0F52BA"),
            AccentHover = ColorTranslator.FromHtml("#0C4196"),
            AccentText = ColorTranslator.FromHtml("#FFFFFF"),
            Danger = ColorTranslator.FromHtml("#B91C1C"),
            DangerHover = ColorTranslator.FromHtml("#991B1B"),
            DangerText = ColorTranslator.FromHtml("#FFFFFF"),
            WarningBackground = ColorTranslator.FromHtml("#FEF3C7"),
            WarningText = ColorTranslator.FromHtml("#78350F"),
            WarningBorder = ColorTranslator.FromHtml("#B45309"),
            ErrorBackground = ColorTranslator.FromHtml("#FEE2E2"),
            ErrorText = ColorTranslator.FromHtml("#991B1B"),
            ErrorBorder = ColorTranslator.FromHtml("#B91C1C"),
            SelectionBackground = ColorTranslator.FromHtml("#DBEAFE"),
            SelectionText = ColorTranslator.FromHtml("#0F172A"),
            OrphanText = ColorTranslator.FromHtml("#9A3412")
        };

        public static readonly ThemePalette Dark = new ThemePalette
        {
            IsDark = true,
            Background = ColorTranslator.FromHtml("#0F172A"),
            Surface = ColorTranslator.FromHtml("#1E293B"),
            SurfaceAlt = ColorTranslator.FromHtml("#273449"),
            Border = ColorTranslator.FromHtml("#475569"),
            ControlBorder = ColorTranslator.FromHtml("#94A3B8"),
            FocusBorder = ColorTranslator.FromHtml("#60A5FA"),
            Text = ColorTranslator.FromHtml("#F8FAFC"),
            MutedText = ColorTranslator.FromHtml("#CBD5E1"),
            Accent = ColorTranslator.FromHtml("#1D4ED8"),
            AccentHover = ColorTranslator.FromHtml("#2563EB"),
            AccentText = ColorTranslator.FromHtml("#FFFFFF"),
            Danger = ColorTranslator.FromHtml("#B91C1C"),
            DangerHover = ColorTranslator.FromHtml("#DC2626"),
            DangerText = ColorTranslator.FromHtml("#FFFFFF"),
            WarningBackground = ColorTranslator.FromHtml("#451A03"),
            WarningText = ColorTranslator.FromHtml("#FDE68A"),
            WarningBorder = ColorTranslator.FromHtml("#F59E0B"),
            ErrorBackground = ColorTranslator.FromHtml("#450A0A"),
            ErrorText = ColorTranslator.FromHtml("#FECACA"),
            ErrorBorder = ColorTranslator.FromHtml("#F87171"),
            SelectionBackground = ColorTranslator.FromHtml("#1E3A8A"),
            SelectionText = ColorTranslator.FromHtml("#F8FAFC"),
            OrphanText = ColorTranslator.FromHtml("#FDE68A")
        };

        public static double ContrastRatio(Color a, Color b)
        {
            double l1 = RelativeLuminance(a);
            double l2 = RelativeLuminance(b);
            if (l1 < l2)
            {
                double tmp = l1;
                l1 = l2;
                l2 = tmp;
            }
            return (l1 + 0.05) / (l2 + 0.05);
        }

        public static void SetRole(Control control, ThemeRole role)
        {
            if (control == null)
            {
                return;
            }
            RoleBox box = Roles.GetOrCreateValue(control);
            box.Role = role;
        }

        public static Panel WrapWithBorder(Control inner, bool padInput = false)
        {
            Panel outer = new Panel();
            outer.Padding = new Padding(1);
            outer.Margin = Padding.Empty;
            SetRole(outer, ThemeRole.ControlBorder);

            ControlStateBox outerState = ControlStates.GetOrCreateValue(outer);
            outerState.Palette = Light;

            if (padInput)
            {
                Panel innerPad = new Panel();
                innerPad.Dock = DockStyle.Fill;
                innerPad.Padding = new Padding(8, 5, 8, 5);
                SetRole(innerPad, ThemeRole.Surface);

                inner.Dock = DockStyle.Fill;
                innerPad.Controls.Add(inner);
                outer.Controls.Add(innerPad);

                int targetHeight = Math.Max(28, inner.PreferredSize.Height + innerPad.Padding.Vertical + outer.Padding.Vertical);
                outer.Size = new Size(200, targetHeight);
                outer.MinimumSize = new Size(0, targetHeight);
                inner.FontChanged += delegate
                {
                    int updatedHeight = Math.Max(28, inner.PreferredSize.Height + innerPad.Padding.Vertical + outer.Padding.Vertical);
                    outer.MinimumSize = new Size(0, updatedHeight);
                    outer.Height = updatedHeight;
                };
            }
            else
            {
                inner.Dock = DockStyle.Fill;
                outer.Controls.Add(inner);
            }

            inner.Enter += delegate
            {
                outerState.Focused = true;
                ThemePalette p = outerState.Palette ?? Light;
                outer.BackColor = p.FocusBorder;
            };
            inner.Leave += delegate
            {
                outerState.Focused = false;
                ThemePalette p = outerState.Palette ?? Light;
                outer.BackColor = p.ControlBorder;
            };

            return outer;
        }

        public static void Apply(Control root, ThemePalette palette)
        {
            if (root == null)
            {
                return;
            }
            ThemePalette active = palette ?? Light;
            root.SuspendLayout();
            try
            {
                ApplyRecursive(root, active);
            }
            finally
            {
                root.ResumeLayout(true);
            }
        }

        private static void ApplyRecursive(Control control, ThemePalette palette)
        {
            ThemeRole role = GetRole(control);

            if (control is Form)
            {
                control.BackColor = palette.Background;
                control.ForeColor = palette.Text;
            }
            else if (control is Button)
            {
                ApplyButton((Button)control, role, palette);
            }
            else if (control is TextBox)
            {
                ApplyTextBox((TextBox)control, role, palette);
            }
            else if (control is ListView)
            {
                control.BackColor = palette.Surface;
                control.ForeColor = palette.Text;
                control.Invalidate();
            }
            else if (control is TreeView)
            {
                TreeView tv = (TreeView)control;
                tv.BackColor = palette.Surface;
                tv.ForeColor = palette.Text;
                tv.LineColor = palette.ControlBorder;
                tv.Invalidate();
            }
            else if (control is Label)
            {
                ApplyLabel((Label)control, role, palette);
            }
            else if (control is CheckBox)
            {
                control.ForeColor = palette.Text;
                control.BackColor = Color.Transparent;
            }
            else if (control is Panel || control is GroupBox)
            {
                ApplyContainer(control, role, palette);
            }
            else
            {
                control.BackColor = palette.Background;
                control.ForeColor = palette.Text;
            }

            foreach (Control child in control.Controls)
            {
                ApplyRecursive(child, palette);
            }
        }

        private static ThemeRole GetRole(Control control)
        {
            RoleBox box;
            if (Roles.TryGetValue(control, out box))
            {
                return box.Role;
            }
            return ThemeRole.Default;
        }

        private static void ApplyContainer(Control control, ThemeRole role, ThemePalette palette)
        {
            switch (role)
            {
                case ThemeRole.Surface:
                    control.BackColor = palette.Surface;
                    control.ForeColor = palette.Text;
                    break;
                case ThemeRole.SurfaceAlt:
                    control.BackColor = palette.SurfaceAlt;
                    control.ForeColor = palette.Text;
                    break;
                case ThemeRole.ControlBorder:
                    ControlStateBox state = ControlStates.GetOrCreateValue(control);
                    state.Palette = palette;
                    control.BackColor = state.Focused ? palette.FocusBorder : palette.ControlBorder;
                    break;
                case ThemeRole.Divider:
                    control.BackColor = palette.Border;
                    break;
                case ThemeRole.WarningBanner:
                    control.BackColor = palette.WarningBorder;
                    control.ForeColor = palette.WarningText;
                    break;
                case ThemeRole.ErrorBanner:
                    control.BackColor = palette.ErrorBorder;
                    control.ForeColor = palette.ErrorText;
                    break;
                default:
                    if (control.Parent != null)
                    {
                        ThemeRole parentRole = GetRole(control.Parent);
                        if (parentRole == ThemeRole.WarningBanner)
                        {
                            control.BackColor = palette.WarningBackground;
                            control.ForeColor = palette.WarningText;
                            break;
                        }
                        if (parentRole == ThemeRole.ErrorBanner)
                        {
                            control.BackColor = palette.ErrorBackground;
                            control.ForeColor = palette.ErrorText;
                            break;
                        }
                    }
                    control.BackColor = palette.Background;
                    control.ForeColor = palette.Text;
                    break;
            }
        }

        private static void ApplyLabel(Label label, ThemeRole role, ThemePalette palette)
        {
            label.BackColor = Color.Transparent;
            switch (role)
            {
                case ThemeRole.MutedText:
                    label.ForeColor = palette.MutedText;
                    break;
                case ThemeRole.HeadingText:
                    label.ForeColor = palette.Text;
                    break;
                case ThemeRole.WarningText:
                    label.ForeColor = palette.WarningText;
                    break;
                case ThemeRole.ErrorText:
                    label.ForeColor = palette.ErrorText;
                    break;
                default:
                    label.ForeColor = palette.Text;
                    break;
            }
        }

        private static void ApplyTextBox(TextBox textBox, ThemeRole role, ThemePalette palette)
        {
            if (role == ThemeRole.MonoReadOnly)
            {
                textBox.BackColor = palette.Surface;
                textBox.ForeColor = palette.Text;
                return;
            }
            textBox.BackColor = palette.Surface;
            textBox.ForeColor = palette.Text;
        }

        private static void ApplyButton(Button button, ThemeRole role, ThemePalette palette)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.Cursor = Cursors.Hand;
            button.UseMnemonic = false;

            ControlStateBox state = ControlStates.GetOrCreateValue(button);
            state.Palette = palette;

            if (!state.Hooked)
            {
                state.Hooked = true;
                button.EnabledChanged += delegate
                {
                    ThemePalette current = state.Palette ?? Light;
                    UpdateButtonColors(button, GetRole(button), current);
                };
                button.Paint += delegate(object sender, PaintEventArgs e)
                {
                    if (button.Enabled)
                    {
                        return;
                    }
                    ThemePalette current = state.Palette ?? Light;
                    using (SolidBrush bgBrush = new SolidBrush(current.SurfaceAlt))
                    {
                        e.Graphics.FillRectangle(bgBrush, button.ClientRectangle);
                    }
                    Rectangle borderRect = new Rectangle(0, 0, Math.Max(0, button.Width - 1), Math.Max(0, button.Height - 1));
                    using (Pen borderPen = new Pen(current.ControlBorder))
                    {
                        e.Graphics.DrawRectangle(borderPen, borderRect);
                    }
                    TextRenderer.DrawText(
                        e.Graphics,
                        button.Text,
                        button.Font,
                        button.ClientRectangle,
                        current.MutedText,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                    );
                };
            }

            UpdateButtonColors(button, role, palette);
        }

        private static void UpdateButtonColors(Button button, ThemeRole role, ThemePalette palette)
        {
            if (!button.Enabled)
            {
                button.BackColor = palette.SurfaceAlt;
                button.ForeColor = palette.MutedText;
                button.FlatAppearance.BorderColor = palette.ControlBorder;
                button.FlatAppearance.MouseOverBackColor = palette.SurfaceAlt;
                button.FlatAppearance.MouseDownBackColor = palette.SurfaceAlt;
                return;
            }

            if (role == ThemeRole.PrimaryButton)
            {
                button.BackColor = palette.Accent;
                button.ForeColor = palette.AccentText;
                button.FlatAppearance.BorderColor = palette.IsDark ? palette.FocusBorder : palette.Accent;
                button.FlatAppearance.MouseOverBackColor = palette.AccentHover;
                button.FlatAppearance.MouseDownBackColor = palette.Accent;
            }
            else if (role == ThemeRole.DangerButton)
            {
                button.BackColor = palette.Danger;
                button.ForeColor = palette.DangerText;
                button.FlatAppearance.BorderColor = palette.IsDark ? palette.ErrorBorder : palette.Danger;
                button.FlatAppearance.MouseOverBackColor = palette.DangerHover;
                button.FlatAppearance.MouseDownBackColor = palette.Danger;
            }
            else
            {
                button.BackColor = palette.Surface;
                button.ForeColor = palette.Text;
                button.FlatAppearance.BorderColor = palette.ControlBorder;
                button.FlatAppearance.MouseOverBackColor = palette.SurfaceAlt;
                button.FlatAppearance.MouseDownBackColor = palette.Border;
            }
        }

        private static double RelativeLuminance(Color c)
        {
            double r = LinearizeChannel(c.R);
            double g = LinearizeChannel(c.G);
            double b = LinearizeChannel(c.B);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }

        private static double LinearizeChannel(byte channel)
        {
            double value = channel / 255.0;
            return value <= 0.03928
                ? value / 12.92
                : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}
