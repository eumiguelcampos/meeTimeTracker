using System.Drawing;
using System.Windows.Forms;

namespace meeTimeTracker;

/// Janelinha pequena, sempre por cima, que abre ao clicar no ícone da bandeja e mostra o tempo em tempo real.
public class Flyout : Form
{
    readonly Label lblStatus = new(), lblPrograma = new(), lblTempo = new(), lblHoje = new();

    public Flyout()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(26, 26, 26);
        ForeColor = Color.White;
        Size = new Size(264, 150);

        lblStatus.SetBounds(16, 12, 232, 18);
        lblStatus.ForeColor = Color.FromArgb(191, 191, 191);
        lblStatus.Font = new Font("Segoe UI", 8.5f);
        lblPrograma.SetBounds(16, 32, 232, 20);
        lblPrograma.Font = new Font("Segoe UI Semibold", 10f);
        lblTempo.SetBounds(16, 54, 232, 46);
        lblTempo.Font = new Font("Segoe UI Light", 28f);
        lblHoje.SetBounds(16, 110, 232, 18);
        lblHoje.ForeColor = Color.FromArgb(191, 191, 191);
        lblHoje.Font = new Font("Segoe UI", 8.5f);
        Controls.AddRange(new Control[] { lblStatus, lblPrograma, lblTempo, lblHoje });
    }

    /// Não pega o foco ao aparecer (assim não interrompe o programa que está em uso).
    protected override bool ShowWithoutActivation => true;

    public void Posicionar()
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(area.Right - Width - 12, area.Bottom - Height - 12);
    }

    public void Atualizar(string status, string programa, string tempo, string hoje)
    {
        lblStatus.Text = status;
        lblPrograma.Text = programa;
        lblTempo.Text = tempo;
        lblHoje.Text = hoje;
    }
}
