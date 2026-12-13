// Icona vicino all'orologio: doppio clic o "Apri" aprono la finestra; "Collega iPhone" la apre sulle
// Impostazioni, dove c'è il QR; "Esci" chiude il programma.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace QuantoResta.App
{
    class Vassoio : ApplicationContext
    {
        readonly NotifyIcon icona;

        public Vassoio()
        {
            var menu = new ContextMenuStrip();
            var apri = new ToolStripMenuItem("Apri Quanto Resta", null, delegate { Finestra.Apri(); });
            apri.Font = new Font(apri.Font, FontStyle.Bold);
            menu.Items.Add(apri);
            menu.Items.Add(new ToolStripMenuItem("Collega iPhone", null, delegate { Finestra.Apri("#impostazioni"); }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Esci", null, delegate { ExitThread(); }));

            Icon ic = null;
            try { ic = Icon.ExtractAssociatedIcon(Aggiornamento.PercorsoExe()); } catch (Exception) { }
            icona = new NotifyIcon
            {
                Icon = ic ?? SystemIcons.Application,
                Text = Program.Nome,
                ContextMenuStrip = menu,
                Visible = true
            };
            icona.DoubleClick += delegate { Finestra.Apri(); };
        }

        protected override void ExitThreadCore()
        {
            icona.Visible = false;
            icona.Dispose();
            base.ExitThreadCore();
        }
    }
}
