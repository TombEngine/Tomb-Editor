using DarkUI.Config;
using DarkUI.Extensions;
using System.Drawing;
using System.Windows.Forms;
using DarkUI.Icons;
using DarkUI.Controls;

namespace DarkUI.Renderers
{
    public class DarkToolStripRenderer : DarkMenuRenderer
    {
        #region Initialization Region

        protected override void InitializeItem(ToolStripItem item)
        {
            base.InitializeItem(item);

            if (item.GetType() == typeof(ToolStripSeparator))
            {
                var castItem = (ToolStripSeparator)item;
                if (!castItem.IsOnDropDown)
                    item.Margin = new Padding(0, 0, 2, 0);
            }

            if (item is ToolStripButton)
            {
                item.AutoSize = false;
                item.Size = new Size(24, 24);
            }
        }

        #endregion

        #region Render Region

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            base.OnRenderToolStripBackground(e);

            var g = e.Graphics;

            if (e.ToolStrip is ToolStripOverflow)
            {
                using (var p = new Pen(Colors.GrayBackground))
                {
                    var rect = new Rectangle(e.AffectedBounds.Left, e.AffectedBounds.Top, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
                    g.DrawRectangle(p, rect);
                }
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip.GetType() != typeof(ToolStrip))
                base.OnRenderToolStripBorder(e);
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var g = e.Graphics;

            var rect = new Rectangle(0, 1, e.Item.Width, e.Item.Height - 2);

            if (e.Item.Selected || e.Item.Pressed)
            {
                using (var b = new SolidBrush(Colors.GraySelection))
                {
                    g.FillRectangle(b, rect);
                }
            }

            if (e.Item is ToolStripButton)
            {
                var castItem = (ToolStripButton)e.Item;

                if (castItem.Checked && e.ToolStrip.Enabled)
                {
                    using (var b = new SolidBrush(Colors.HighlightFill))
                    {
                        g.FillRectangle(b, rect);
                    }

                    using (var p = new Pen(Colors.HighlightBase))
                    {
                        var modRect = new Rectangle(rect.Left, rect.Top, rect.Width - 1, rect.Height - 1);
                        g.DrawRectangle(p, modRect);
                    }
                }

                if (castItem.Checked && castItem.Selected)
                {
                    var modRect = new Rectangle(rect.Left, rect.Top, rect.Width - 1, rect.Height - 1);
                    using (var p = new Pen(Colors.GrayHighlight))
                    {
                        g.DrawRectangle(p, modRect);
                    }
                }
            }
        }

        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var g = e.Graphics;

            var rect = new Rectangle(0, 1, e.Item.Width, e.Item.Height - 2);

            if (e.Item.Selected || e.Item.Pressed)
            {
                using (var b = new SolidBrush(Colors.GraySelection))
                {
                    g.FillRectangle(b, rect);
                }
            }
        }

        protected override void OnRenderGrip(ToolStripGripRenderEventArgs e)
        {
            if (e.GripStyle == ToolStripGripStyle.Hidden)
                return;

            var g = e.Graphics;

            using (var img = MenuIcons.grip.SetColor(Colors.LightBorder))
            {
                g.DrawImage(img, new Point(e.AffectedBounds.Left, e.AffectedBounds.Top));
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            var g = e.Graphics;

            var castItem = (ToolStripSeparator)e.Item;
            if (castItem.IsOnDropDown)
            {
                base.OnRenderSeparator(e);
                return;
            }

            if(e.ToolStrip.LayoutStyle == ToolStripLayoutStyle.VerticalStackWithOverflow)
            {
                var rect = new Rectangle(3, 3, e.Item.Width - 2, 2);

                using (var p = new Pen(Colors.DarkBorder))
                {
                    g.DrawLine(p, rect.Left, rect.Top - 1, rect.Width, rect.Top - 1);
                }

                using (var p = new Pen(Colors.LightBorder))
                {
                    g.DrawLine(p, rect.Left, rect.Top, rect.Width, rect.Top);
                }
            }
            else
            {
                var rect = new Rectangle(3, 3, 2, e.Item.Height - 4);

                using (var p = new Pen(Colors.DarkBorder))
                {
                    g.DrawLine(p, rect.Left, rect.Top, rect.Left, rect.Height);
                }

                using (var p = new Pen(Colors.LightBorder))
                {
                    g.DrawLine(p, rect.Left + 1, rect.Top, rect.Left + 1, rect.Height);
                }
            }
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;

            if (e.Image == null)
                return;

            g.DrawImage(e.Image.SetOpacity(Colors.Brightness), new Point(e.ImageRectangle.Left, e.ImageRectangle.Top));

            var overlayColor = Colors.GrayBackground;
            if (e.Item is ToolStripButton && ((ToolStripButton)e.Item).Checked)
                overlayColor = Colors.HighlightFill;

            // Dim more if disabled
            if (!e.Item.Enabled)
                using (var b = new SolidBrush(overlayColor.MultiplyAlpha(0.7f)))
                    g.FillRectangle(b, e.ImageRectangle);
        }

        protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var g = e.Graphics;

            var rect = new Rectangle(0, 2, e.Item.Width - 3, e.Item.Height - 5);

            var castItem = (ToolStripOverflowButton)e.Item;

            Color bgColor = Colors.GrayBackground;
            if (castItem.Selected)
                bgColor = Colors.LighterBackground;
            if (castItem.Pressed)
                bgColor = Colors.GrayBackground;

            using (var b = new SolidBrush(bgColor))
            {
                g.FillRectangle(b, rect);
            }

            g.DrawImage(ScrollIcons.scrollbar_arrow_hot,
                e.Item.Width / 2 - ScrollIcons.scrollbar_arrow_hot.Width  / 2 - 2,
                e.Item.Height/ 2 - ScrollIcons.scrollbar_arrow_hot.Height / 2 - 1);
        }

        #endregion
    }
}
