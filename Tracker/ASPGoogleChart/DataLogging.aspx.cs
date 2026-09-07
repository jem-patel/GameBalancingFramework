using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using System.Web.Configuration;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace ASPGoogleChart
{
    public partial class DataLogging : System.Web.UI.Page
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (Page.Request.HttpMethod == "POST")
            {
                string Score = (Request.Form["Score"]);
                string Date = (Request.Form["Date"]);

                ConnectBD(Score, Date);

                Response.Clear();
                Response.ContentType = "application/text; charset=utf-8";
                Response.Write("Added Value: " + Score);
                Response.End();
            }
        }

        public void ConnectBD(string score, string date)
        {
            SqlConnection con = new SqlConnection(WebConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString);

            System.Data.SqlClient.SqlCommand cmd = new System.Data.SqlClient.SqlCommand();

            con.Open();
            if (con.State == System.Data.ConnectionState.Open)
            {

                if (score != null)
                {
                    cmd.CommandType = System.Data.CommandType.Text;
                    cmd.CommandText = "INSERT INTO Health(Health,UserDate) Values (" + score + ",'" + date + "')";
                    cmd.Connection = con;

                    int rowsAffected = cmd.ExecuteNonQuery();
                    if (rowsAffected == 1)
                    {
                        //Success notification
                        DisplayMessage(this, "Added To Database");

                    }
                    else
                    {
                        //Error notification
                        DisplayMessage(this, "Unable to add to Database");
                    }
                }

            }
            con.Close();
        }

        static public void DisplayMessage(Control page, string msg)
        {
            string myScript = String.Format("alert('{0}')", msg);
            ScriptManager.RegisterStartupScript(page, page.GetType(), "MyScript", myScript, true);
        }
    }
}