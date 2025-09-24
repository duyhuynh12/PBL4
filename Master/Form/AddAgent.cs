using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Master
{
    public partial class AddAgent : Form
    {
        public string AgentIP { get; private set; }
        public int AgentPort { get; private set; }

        public AddAgent()
        {
            InitializeComponent();
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            string ip = txtIP.Text.Trim();
            int port;

            if (string.IsNullOrEmpty(ip) || !int.TryParse(txtPort.Text.Trim(), out port))
            {
                MessageBox.Show("Vui lòng nhập IP và Port hợp lệ!", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            AgentIP = ip;
            AgentPort = port;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }
    }

}
