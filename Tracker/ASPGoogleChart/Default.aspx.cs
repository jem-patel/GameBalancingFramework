using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Linq;
using System.Reflection;
using System.Web;
using System.Web.Configuration;
using System.Web.UI;
using System.Web.UI.WebControls;
using System.Xml;

namespace ASPGoogleChart
{
    public partial class _Default : Page
    {
        private string conString;
        private SqlConnection conn;
        private string db;
        private string log;
        private string pass;

        protected void Page_Load(object sender, EventArgs e)
        {
            TextBox3.Attributes.Add("value", TextBox3.Text);
        }

        protected void Button1_Click(object sender, EventArgs e)
        {
            if (LoginServer(db, log, pass) == true)
            {

                Configuration myWebConfig = System.Web.Configuration.WebConfigurationManager.OpenWebConfiguration("~");

                myWebConfig.ConnectionStrings.ConnectionStrings["DefaultConnection"].ConnectionString = @conString;  
                myWebConfig.Save();

                Label1.Text = "Logging In";

                //Server.Transfer("GoogleChart.aspx", true);
                Response.Redirect("GoogleChart.aspx");
            }
            else
            {
                Label1.Text = "Failed to Login";
            }
        }

        protected void Textbox1_TextChanged(object sender, EventArgs e)
        {
            db = TextBox1.Text;
        }

        protected void Textbox2_TextChanged(object sender, EventArgs e)
        {
            log = TextBox2.Text;
        }

        protected void Textbox3_TextChanged(object sender, EventArgs e)
        {
            pass = TextBox3.Text;
        }
 
        private bool LoginServer( String Db, String Log, String Pass)
        {

            conString =
           "Server=127.0.0.1;" +
           " database=" + TextBox1.Text + ";" +
           " User=" + TextBox2.Text + ";" +
           " Password=" + TextBox3.Text + ";";

            try
            {
                conn = new SqlConnection(conString);
                conn.Open();
                conn.Close();
                return true;
            }
            catch (SqlException e)
            {
                if (e.Message != null)
                    Console.WriteLine("SQL Error: {0}", e.Message);

                return false; 
            }
        }      

    }
}