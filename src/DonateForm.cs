using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QingBi
{
    // 打赏支持弹窗：显示本机保存的微信 / 支付宝收款码，也可在弹窗里选择自己的收款码图片
    public class DonateForm : Form
    {
        PictureBox picWechat, picAlipay;
        Label lblWechatTip, lblAlipayTip;
        Button btnWechat, btnAlipay;

        public DonateForm()
        {
            Text = "打赏支持 · 轻壁";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(540, 470);
            BackColor = Theme.P.Bg;
            ForeColor = Theme.P.Text;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            Label title = new Label();
            title.Text = "♥  请作者喝杯奶茶";
            title.Font = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold);
            title.ForeColor = Theme.P.Text;
            title.AutoSize = true;
            title.Location = new Point(28, 20);
            Controls.Add(title);

            Label sub = new Label();
            sub.Text = "轻壁永久免费、无广告。如果它帮到了你，欢迎扫码打赏支持后续更新；打赏全凭自愿，不影响任何功能。";
            sub.ForeColor = Theme.P.Muted;
            sub.Font = new Font("Microsoft YaHei UI", 9f);
            sub.AutoSize = false;
            sub.Size = new Size(484, 42);
            sub.Location = new Point(30, 60);
            Controls.Add(sub);

            Panel cardW = BuildQrCard(28, 112, "微信收款码", out picWechat, out lblWechatTip, out btnWechat);
            Controls.Add(cardW);
            Panel cardA = BuildQrCard(282, 112, "支付宝收款码", out picAlipay, out lblAlipayTip, out btnAlipay);
            Controls.Add(cardA);

            btnWechat.Click += delegate { PickQr(true); };
            btnAlipay.Click += delegate { PickQr(false); };

            Label note = new Label();
            note.Text = "收款码只保存在本机，不会上传。也可把图片命名为 donate_wechat.png / donate_alipay.png 放在程序目录，分发给他人时可直接显示。";
            note.ForeColor = Theme.P.Muted;
            note.Font = new Font("Microsoft YaHei UI", 8.3f);
            note.AutoSize = false;
            note.Size = new Size(484, 42);
            note.Location = new Point(30, 372);
            Controls.Add(note);

            Button btnClose = new Button();
            btnClose.Text = "关闭";
            btnClose.Size = new Size(88, 34);
            btnClose.Location = new Point(428, 420);
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderColor = Theme.P.InputBorder;
            btnClose.BackColor = Theme.P.BtnSoft;
            btnClose.ForeColor = Theme.P.Text;
            btnClose.Cursor = Cursors.Hand;
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnClose);

            RefreshQr();
        }

        Panel BuildQrCard(int x, int y, string caption, out PictureBox pic, out Label tip, out Button btn)
        {
            Panel card = new Panel();
            card.Location = new Point(x, y);
            card.Size = new Size(230, 250);
            card.BackColor = Theme.P.Card;
            card.BorderStyle = BorderStyle.FixedSingle;

            Label cap = new Label();
            cap.Text = caption;
            cap.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
            cap.ForeColor = Theme.P.Text;
            cap.AutoSize = true;
            cap.Location = new Point(14, 10);
            card.Controls.Add(cap);

            Panel box = new Panel();
            box.Location = new Point(20, 38);
            box.Size = new Size(188, 142);
            box.BackColor = Theme.P.InputBg;
            box.BorderStyle = BorderStyle.FixedSingle;
            card.Controls.Add(box);

            pic = new PictureBox();
            pic.Dock = DockStyle.Fill;
            pic.SizeMode = PictureBoxSizeMode.Zoom;
            pic.BackColor = Color.Transparent;
            pic.Visible = false;
            box.Controls.Add(pic);

            tip = new Label();
            tip.Dock = DockStyle.Fill;
            tip.TextAlign = ContentAlignment.MiddleCenter;
            tip.ForeColor = Theme.P.Muted;
            tip.Font = new Font("Microsoft YaHei UI", 8.8f);
            tip.Text = "暂未设置收款码";
            box.Controls.Add(tip);

            btn = new Button();
            btn.Text = "选择收款码图片";
            btn.Size = new Size(188, 32);
            btn.Location = new Point(20, 198);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderColor = Theme.P.InputBorder;
            btn.BackColor = Theme.P.BtnSoft;
            btn.ForeColor = Theme.P.Text;
            btn.Cursor = Cursors.Hand;
            card.Controls.Add(btn);
            return card;
        }

        string FindQrFile(bool wechat)
        {
            string local = wechat ? Paths.DonateWechatFile : Paths.DonateAlipayFile;
            if (File.Exists(local)) return local;
            string name = wechat ? "donate_wechat.png" : "donate_alipay.png";
            string bundled = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
            if (File.Exists(bundled)) return bundled;
            return local;
        }

        void RefreshQr()
        {
            LoadQr(picWechat, lblWechatTip, btnWechat, true, "微信收款码");
            LoadQr(picAlipay, lblAlipayTip, btnAlipay, false, "支付宝收款码");
        }

        void LoadQr(PictureBox pic, Label tip, Button btn, bool wechat, string caption)
        {
            try
            {
                string f = FindQrFile(wechat);
                if (File.Exists(f) && new FileInfo(f).Length > 100)
                {
                    using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(f)))
                    using (Image img = Image.FromStream(ms))
                    {
                        Bitmap bmp = new Bitmap(img);
                        if (pic.Image != null) pic.Image.Dispose();
                        pic.Image = bmp;
                    }
                    pic.Visible = true;
                    tip.Visible = false;
                    btn.Text = "更换" + caption;
                    return;
                }
            }
            catch { }
            if (pic.Image != null) { pic.Image.Dispose(); pic.Image = null; }
            pic.Visible = false;
            tip.Text = "暂未设置" + caption + "\r\n点下方按钮选择图片";
            tip.Visible = true;
            btn.Text = "选择" + caption + "图片";
        }

        void PickQr(bool wechat)
        {
            string caption = wechat ? "微信收款码" : "支付宝收款码";
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择" + caption + "图片";
                dlg.Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif|所有文件|*.*";
                if (!File.Exists(Paths.DonateWechatFile) && wechat) dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(dlg.FileName)))
                    using (Image img = Image.FromStream(ms))
                    {
                        Bitmap bmp = new Bitmap(img);
                        string dest = wechat ? Paths.DonateWechatFile : Paths.DonateAlipayFile;
                        if (File.Exists(dest)) File.Delete(dest);
                        bmp.Save(dest, System.Drawing.Imaging.ImageFormat.Png);
                        bmp.Dispose();
                    }
                    RefreshQr();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "收款码图片读取失败：" + ex.Message, "轻壁", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }
}