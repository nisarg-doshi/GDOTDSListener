
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Xml;
using System.Xml.Linq;
using GDOTDSListener.Models;
using System.IO;
using System.Net.Mail;
using System.Net;
using System.Net.Http;
using System.Configuration;

namespace GDOTDSListener.Controllers
{
    public class ReceiverController : Controller
    {
        //
        // GET: /Reciever/
       
        public ActionResult Index()
        {
            HttpRequestMessage request = new HttpRequestMessage();
            Request objRequest = new Request();
            string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
            string AppURL = ConfigurationManager.AppSettings["CatsApp"];
            try
            {
                if (Request.ContentType.ToLower().Contains("xml") == true)
                {
                    StreamReader sr = new StreamReader(Request.InputStream);
                    string xml = sr.ReadToEnd();
                    objRequest.ProcessRequest(xml, false);

                }
                
            }
            catch (Exception ex)
            {
                string detailedErrorMessage = String.Format("ErrorMessage-{0}- InnerException- {1} - StackTrace- {2}", ex.Message, ex.InnerException, ex.StackTrace);
                string url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", AppURL, ControllerActionLogError, null, ex.Message.Replace("&","-amp")+"-DetailedMessage- "+detailedErrorMessage, "RecieverControllerIndex", null, null, "");
                objRequest.ExecuteRequest(url);
                return new HttpStatusCodeResult(HttpStatusCode.OK);
            }
            return new HttpStatusCodeResult(HttpStatusCode.OK);
        }

        public ActionResult TestXml()
        {
            HttpRequestMessage request = new HttpRequestMessage();
            Request objRequest = new Request();
            ATESD objATESD = new ATESD();
            string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
            string AppURL = ConfigurationManager.AppSettings["CatsApp"];
            try
            {
                string projectDirectory = $"{Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory).FullName}\\XMLFiles";
                var xmlFileName = Request.QueryString["xmlFile"];
                var xmlFileFullPath = Request.QueryString["xmlPath"];
                string xmlPath = string.Empty;
                if (!String.IsNullOrEmpty(xmlFileName))
                {
                    xmlPath = $"{projectDirectory}\\{xmlFileName}";
                }
                else if (!String.IsNullOrEmpty(xmlFileFullPath))
                {
                    xmlPath = $"{xmlFileFullPath}";
                }
                else
                {
                    xmlPath = $"{projectDirectory}\\{objATESD.GetConfigValue("TestXMLFile")}";
                }

                objATESD.LogMessage(null, "TestXML", xmlPath);
                StreamReader file = new System.IO.StreamReader(@xmlPath);
                string xml = file.ReadToEnd();

                objRequest.ProcessRequest(xml, false);
            }
            catch (Exception ex)
            {
                string detailedErrorMessage = String.Format("ErrorMessage-{0}- InnerException- {1} - StackTrace- {2}", ex.Message, ex.InnerException, ex.StackTrace);
                string url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", AppURL, ControllerActionLogError, null, ex.Message.Replace("&", "-amp") + "-DetailedMessage- " + detailedErrorMessage, "RecieverControllerIndex", null, null, "");
                //objRequest.ExecuteRequest(url);
                return new HttpStatusCodeResult(HttpStatusCode.OK);
            }
            return new HttpStatusCodeResult(HttpStatusCode.OK);
            //return View();
        }

        public ActionResult test()
        {
            return View();
        }

        public ActionResult ProcessFailedRequests()
        {
            string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
            string AppURL = ConfigurationManager.AppSettings["CatsApp"];
            Request objRequest = new Request();
            try
            {
                EnvelopeMessage objEnvelopeMessage = new EnvelopeMessage();
                objEnvelopeMessage.ProcessFailedMessages();
            }
            catch (Exception ex)
            {
                string url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", AppURL, ControllerActionLogError, null, ex.Message, "ProcessFailedMessages", null, null, "");
                objRequest.ExecuteRequest(url);
            }
            return View();
        }
    }
}
