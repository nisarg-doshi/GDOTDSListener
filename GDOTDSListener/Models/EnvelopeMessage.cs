using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Web;
using System.Web.Script.Serialization;

namespace GDOTDSListener.Models
{
    public class EnvelopeMessage
    {
        public int EnvelopeMessageID { get; set; }
        public string ConnectMessage { get; set; }
        public void ProcessFailedMessages()
        {
            List<EnvelopeMessage> objListEnvelopeMessages=null;
            string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
            string ControllerActionGetFailedMessages = ConfigurationManager.AppSettings["ControllerActionGetFailedMessages"];

            string AppURL = ConfigurationManager.AppSettings["CatsApp"];
            Request objRequest = new Request();
            try
            {

                using (WebClient client = new WebClient())
                {
                    client.Credentials = new NetworkCredential(ConfigurationManager.AppSettings["LoginName"], ConfigurationManager.AppSettings["Password"], ConfigurationManager.AppSettings["Domain"]);
                    
                    JavaScriptSerializer objJS = new JavaScriptSerializer();
                    string url = String.Format("{0}/{1}", AppURL, ControllerActionGetFailedMessages);
                    var res = client.UploadString(url, "POST");

                    objListEnvelopeMessages = objJS.Deserialize<List<EnvelopeMessage>>(res);
                }

                foreach (EnvelopeMessage em in objListEnvelopeMessages)
                {
                    if (Convert.ToBoolean(ConfigurationManager.AppSettings["UseXMLSerialization"]))
                    {
                        objRequest.ParseAndProcessXMLUsingSerialization(em.ConnectMessage, true, em.EnvelopeMessageID);
                    }
                    else
                    {
                        objRequest.ParseAndProcessXMLUsingXPath(em.ConnectMessage, true, em.EnvelopeMessageID);
                    }
                    
                }
            }
            catch (Exception ex)
            {
                string url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", AppURL, ControllerActionLogError, null, ex.Message, "ProcessFailedMessages", null, null, "");
                objRequest.ExecuteRequest(url);
            }
        }
    }
}