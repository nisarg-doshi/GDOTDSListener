using ActionMailer.Net.Mvc;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web;
using System.Web.Script.Serialization;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using System.Xml.XPath;


namespace GDOTDSListener.Models
{
    public class Request
    {
        public void ProcessRequest(string xml, bool isFailed)
        {
            if (Convert.ToBoolean(ConfigurationManager.AppSettings["UseXMLSerialization"]))
            {
                ParseAndProcessXMLUsingSerialization(xml, isFailed, null);
            }
            else
            {
                ParseAndProcessXMLUsingXPath(xml, isFailed, null);
            }
        }

        public MemoryStream GenerateStreamFromString(string value)
        {
            return new MemoryStream(Encoding.UTF8.GetBytes(value ?? ""));
        }

        public void ParseAndProcessXMLUsingXPath(string xml, bool isFailed, int? envelopeMsgID)
        {
            XmlDocument xmlDoc = new XmlDocument();
            xmlDoc.LoadXml(xml);
            string docSignXMLNSUri = ConfigurationManager.AppSettings["docSignXMLNSUri"];
            string xPathEnvelopeStatus = ConfigurationManager.AppSettings["xPathEnvelopeStatus"];
            string xPathCustomFields = ConfigurationManager.AppSettings["XPathCustomFields"];
            string GPASAppName = ConfigurationManager.AppSettings["GPASAppName"];
            string GPASSPAAppName = ConfigurationManager.AppSettings["GPASSPAAppName"];
            string GPASAMPSAppName = ConfigurationManager.AppSettings["GPASAMPSAppName"];
            string GPASSZAppName = ConfigurationManager.AppSettings["GPASSZAppName"];
            XmlNamespaceManager docSignNSMGR = new XmlNamespaceManager(xmlDoc.NameTable);
            docSignNSMGR.AddNamespace("docSign", docSignXMLNSUri);
            XmlNode nodeEnvelopeStatus = xmlDoc.SelectSingleNode(xPathEnvelopeStatus, docSignNSMGR);

            #region ATESD changes
            //string ATESDEmail = ConfigurationManager.AppSettings["ATESDEmail"];
            List<ATESD_APPLICATION_CONFIG> listATESDConfig = new List<ATESD_APPLICATION_CONFIG>();
            ATESD objATESD = new ATESD();
            string ATESDEmail = string.Empty;
            using (GPASEntities db = new GPASEntities())
            {
                listATESDConfig = db.ATESD_APPLICATION_CONFIG.Where(x => x.STATUS.ToUpper() == "A").ToList();

                var result = listATESDConfig.Where(x => x.NAME == "ATESDAccountEmail").FirstOrDefault();
                if (result != null)
                {
                    ATESDEmail = result.VALUE;
                }

            }
            #endregion ATESD changes

            if (nodeEnvelopeStatus["CustomFields"] != null && nodeEnvelopeStatus["CustomFields"].FirstChild != null && (nodeEnvelopeStatus["CustomFields"].FirstChild["Value"].InnerText == GPASSPAAppName || nodeEnvelopeStatus["CustomFields"].FirstChild["Value"].InnerText == GPASAppName))
            {

                ProcessSPA_XMLUsingXPath(xml, isFailed, envelopeMsgID, docSignNSMGR, docSignXMLNSUri, xmlDoc);
            }
            else if (nodeEnvelopeStatus["CustomFields"] != null && nodeEnvelopeStatus["CustomFields"].FirstChild != null && nodeEnvelopeStatus["CustomFields"].FirstChild["Value"].InnerText == GPASAMPSAppName)
            {

                ProcessAMPS_XMLUsingXPath(xml, isFailed, envelopeMsgID, docSignNSMGR, docSignXMLNSUri, xmlDoc);
            }
            //speed zone 
            else if (nodeEnvelopeStatus["CustomFields"] != null && nodeEnvelopeStatus["CustomFields"].FirstChild != null && nodeEnvelopeStatus["CustomFields"].FirstChild["Value"].InnerText == GPASSZAppName)
            {

                ProcessSZ_XMLUsingXPath(xml, isFailed, envelopeMsgID, docSignNSMGR, docSignXMLNSUri, xmlDoc);
            }
            else if (nodeEnvelopeStatus["CustomFields"] != null
                && nodeEnvelopeStatus["CustomFields"].FirstChild != null
                && nodeEnvelopeStatus["CustomFields"].FirstChild["Value"].InnerText == "ATESD")
            {

                ProcessATESD_XMLUsingXPath(xml, isFailed, envelopeMsgID, docSignNSMGR, docSignXMLNSUri, xmlDoc);
            }
            #region ATESD changes
            else if (nodeEnvelopeStatus["Email"] != null && nodeEnvelopeStatus["Email"].FirstChild != null && nodeEnvelopeStatus["Email"].FirstChild.Value.ToLower() == ATESDEmail.ToLower())
            {
                ATESD objATSED = new ATESD();
                objATSED.ProcessATSED(xml, docSignNSMGR, listATESDConfig);
            }
            #endregion ATESD changes
            else
            {


                ProcessCATS_XMLUsingXPath(xml, isFailed, envelopeMsgID, docSignNSMGR, docSignXMLNSUri, xmlDoc);
            }



        }

        private void ProcessATESD_XMLUsingXPath(string xml, bool isFailed, int? envelopeMsgID, XmlNamespaceManager docSignNSMGR, string docSignXMLNSUri, XmlDocument xmlDoc)
        {
            string appURL = ConfigurationManager.AppSettings["ATESDAppURL"];
            int envelopeMessageID;
            Guid? envelopeID = Guid.Empty;
            string url = string.Empty;
            string engClientUserID = string.Empty;
            try
            {
                TaskStatus objTaskStatus = new TaskStatus();
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                ServiceResult result = new ServiceResult();
                string processDocusignTask = ConfigurationManager.AppSettings["ATESDProcessDocusignTaskEndPoints"];
                //string updateRecipients = ConfigurationManager.AppSettings["ATESDUpdateRecipientsEndPoints"];
                string insertEnvelopeMessage = ConfigurationManager.AppSettings["ATESDInsertEnvelopeMessageEndPoints"];
                string getRecipientTaskStatus = ConfigurationManager.AppSettings["ATESDGetRecipientTaskStatusEndPoints"];
                string deleteEnvelopeMessage = ConfigurationManager.AppSettings["AMPSDeleteEnvelopeMessageEndPoints"];
                bool isProcessedEmailNotificationRequired = Convert.ToBoolean(ConfigurationManager.AppSettings["isProcessedEmailNotificationRequired"]);

                string xPathEnvelopeStatus = ConfigurationManager.AppSettings["xPathEnvelopeStatus"];
                string xPathRecipientStatus = ConfigurationManager.AppSettings["xPathRecipientStatus"];

                Guid? recipientID = Guid.Empty;

                // create a namespace manager for docusign 'http://www.docusign.net/API/3.0' 

                docSignNSMGR.AddNamespace("docSign", docSignXMLNSUri);

                // get the envelope id from 'EnvelopeStatus' node
                XmlNode nodeEnvelopeStatus = xmlDoc.SelectSingleNode(xPathEnvelopeStatus, docSignNSMGR);
                envelopeID = new Guid(nodeEnvelopeStatus["EnvelopeID"].InnerText);
                string Status = nodeEnvelopeStatus[ConfigurationManager.AppSettings["Status"]].InnerText;

                // Insert docusign request xml in db if the call is not coming to process the failed messages
                if (!isFailed)
                {
                    url = String.Format("{0}/{1}/{2}", appURL, insertEnvelopeMessage, envelopeID);
                    Int32.TryParse(InsertEnvelopeXML(url, xml), out envelopeMessageID);
                }
                else
                {
                    Int32.TryParse(envelopeMsgID.ToString(), out envelopeMessageID);
                }

                IEnumerable<RecipientStatus> objRecipientStatusesList = PrepareRecipientList(xmlDoc, xPathRecipientStatus, docSignNSMGR);
                RecipientStatus objRecipientStatus = new RecipientStatus();

                string applicantClientUserID = ConfigurationManager.AppSettings["ATESDApplicantClientUserID"];

                objRecipientStatus = objRecipientStatusesList
                    .Where(p => p.ClientUserId.Contains(applicantClientUserID))
                    .FirstOrDefault();
                if (objRecipientStatus != null)
                {
                    string workflowStatus = GetATESDTaskStatus(appURL, getRecipientTaskStatus, envelopeID.ToString(), objRecipientStatus.ClientUserId);

                    if ((Status == ConfigurationManager.AppSettings["Completed"] || Status == "Declined")
                        && objRecipientStatus.ClientUserId == engClientUserID
                        && workflowStatus != "Closed")
                    {
                        //char isCarbonCopy = 'N';
                        // get the status of docusign and workflow to avoid overwriting the statuses in processing the failed messages 

                        // if status is 'Declined' then process it as 'reject' otherwise as 'approved'
                        if (objRecipientStatus.Status.ToUpper() == "Completed".ToUpper())
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&actionType={4}&comments={5}&status={6}&clientUserID={7}", appURL, processDocusignTask, envelopeID, objRecipientStatus.Email, "Approve", null, objRecipientStatus.Status, objRecipientStatus.ClientUserId);
                        }
                        else if (objRecipientStatus.Status.ToUpper() == "Declined".ToUpper())
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&actionType={4}&comments={5}&status={6}&clientUserID={7}", appURL, processDocusignTask, envelopeID, objRecipientStatus.Email, "Reject", objRecipientStatus.DeclineReason, objRecipientStatus.Status, objRecipientStatus.ClientUserId);
                        }

                        ExecuteATESDRequest(url);
                        if (isProcessedEmailNotificationRequired)
                        {
                            sendEmail(envelopeID.ToString(), xml, url, "ProcessedEmailSubject", string.Empty);
                        }
                        //delete the message
                        url = String.Format("{0}/{1}/{2}", appURL, deleteEnvelopeMessage, envelopeMessageID);
                        ExecuteATESDRequest(url);
                    }
                    else
                    {

                        //delete the message
                        url = String.Format("{0}/{1}/{2}", appURL, deleteEnvelopeMessage, envelopeMessageID);
                        ExecuteATESDRequest(url);
                    }
                }
                else
                {

                    //delete the message
                    url = String.Format("{0}/{1}/{2}", appURL, deleteEnvelopeMessage, envelopeMessageID);
                    ExecuteATESDRequest(url);
                }
            }
            catch (Exception ex)
            {
                string detailedErrorMessage = String.Format("ErrorMessage-{0}- InnerException- {1} - StackTrace- {2}", ex.Message, ex.InnerException, ex.StackTrace);
                sendEmail(envelopeID.ToString(), xml, url, "FailedEmailSubject", detailedErrorMessage);
                string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
                url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", appURL, ControllerActionLogError, null, detailedErrorMessage + "-ServiceURL-" + url.Replace("&", "-amp"), "ParseAndProcessXML", null, null, "");
                ExecuteRequest(url);
                throw new ApplicationException(url, ex);
            }
        }

        public void ProcessSZ_XMLUsingXPath(string xml, bool isFailed, int? envelopeMsgID, XmlNamespaceManager docSignNSMGR, string docSignXMLNSUri, XmlDocument xmlDoc)
        {
            string SZAppURL = ConfigurationManager.AppSettings["SZAppURL"];
            int envelopeMessageID;
            Guid? envelopeID = Guid.Empty;
            string url = string.Empty;
            string chiefEngClientUserID = string.Empty;
            try
            {
                TaskStatus objTaskStatus = new TaskStatus();
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                ServiceResult result = new ServiceResult();
                string SZProcessDocusignTask = ConfigurationManager.AppSettings["SZProcessDocusignTaskEndPoints"];
                string SZUpdateRecipients = ConfigurationManager.AppSettings["SZUpdateRecipientsEndPoints"];
                string SZInsertEnvelopeMessage = ConfigurationManager.AppSettings["SZInsertEnvelopeMessageEndPoints"];
                string SZGetRecipientTaskStatus = ConfigurationManager.AppSettings["SZGetRecipientTaskStatusEndPoints"];
                string SZDeleteEnvelopeMessage = ConfigurationManager.AppSettings["SZDeleteEnvelopeMessageEndPoints"];
                bool isProcessedEmailNotificationRequired = Convert.ToBoolean(ConfigurationManager.AppSettings["isProcessedEmailNotificationRequired"]);

                string xPathEnvelopeStatus = ConfigurationManager.AppSettings["xPathEnvelopeStatus"];
                string xPathRecipientStatus = ConfigurationManager.AppSettings["xPathRecipientStatus"];

                Guid? recipientID = Guid.Empty;

                // create a nameSZce manager for docusign 'http://www.docusign.net/API/3.0' 

                docSignNSMGR.AddNamespace("docSign", docSignXMLNSUri);

                // get the envelope id from 'EnvelopeStatus' node
                XmlNode nodeEnvelopeStatus = xmlDoc.SelectSingleNode(xPathEnvelopeStatus, docSignNSMGR);
                envelopeID = new Guid(nodeEnvelopeStatus["EnvelopeID"].InnerText);
                string Status = nodeEnvelopeStatus[ConfigurationManager.AppSettings["Status"]].InnerText;

                // Insert docusign request xml in db if the call is not coming to process the failed messages
                if (!isFailed)
                {
                    url = String.Format("{0}/{1}?envelopeId={2}", SZAppURL, SZInsertEnvelopeMessage, envelopeID);
                    Int32.TryParse(InsertEnvelopeXML(url, xml), out envelopeMessageID);
                }
                else
                {
                    Int32.TryParse(envelopeMsgID.ToString(), out envelopeMessageID);
                }

                IEnumerable<RecipientStatus> objRecipientStatusesList = PrepareRecipientList(xmlDoc, xPathRecipientStatus, docSignNSMGR);
                // List<RecipientStatus> objRecipientStatus = new List<RecipientStatus>();

                var docuSigners = ConfigurationManager.AppSettings["SZDocuSignerList"];
                string[] docuSignerList = docuSigners.Split(',');
                var objFRecipientStatusesList = objRecipientStatusesList.Where(p => docuSignerList.Contains(p.ClientUserId)).ToList();
                foreach (var objRecipientStatus in objFRecipientStatusesList)
                {


                    string workflowStatus = GetSZTaskStatus(SZAppURL, SZGetRecipientTaskStatus, envelopeID.ToString(), objRecipientStatus.ClientUserId);

                    if ((Status == ConfigurationManager.AppSettings["Completed"] || Status == "Declined") && workflowStatus != "Closed")
                    {
                        //char isCarbonCopy = 'N';
                        // get the status of docusign and workflow to avoid overwriting the statuses in processing the failed messages 

                        // if status is 'Declined' then process it as 'reject' otherwise as 'approved'
                        if (objRecipientStatus.Status.ToUpper() == "Completed".ToUpper())
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&actionType={4}&comments={5}&Status={6}&clientUserID={7}", SZAppURL, SZProcessDocusignTask, envelopeID, objRecipientStatus.Email, "Approve", null, objRecipientStatus.Status, objRecipientStatus.ClientUserId);
                        }
                        else if (objRecipientStatus.Status.ToUpper() == "Declined".ToUpper())
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&actionType={4}&comments={5}&Status={6}&clientUserID={7}", SZAppURL, SZProcessDocusignTask, envelopeID, objRecipientStatus.Email, "Reject", objRecipientStatus.DeclineReason, objRecipientStatus.Status, objRecipientStatus.ClientUserId);
                        }

                        ExecuteSZRequest(url, ConfigurationManager.AppSettings["LoginName"], ConfigurationManager.AppSettings["Password"]);
                        if (isProcessedEmailNotificationRequired)
                        {
                            sendEmail(envelopeID.ToString(), xml, url, "ProcessedEmailSubject", string.Empty);
                        }
                        //delete the message
                        url = String.Format("{0}/{1}?envMsgId={2}", SZAppURL, SZDeleteEnvelopeMessage, envelopeMessageID);
                        ExecuteSZRequest(url, ConfigurationManager.AppSettings["LoginName"], ConfigurationManager.AppSettings["Password"]);

                    }
                    else
                    {
                        //delete the message
                        url = String.Format("{0}/{1}?envMsgId={2}", SZAppURL, SZDeleteEnvelopeMessage, envelopeMessageID);
                        ExecuteSZRequest(url, ConfigurationManager.AppSettings["LoginName"], ConfigurationManager.AppSettings["Password"]);
                    }
                }
            }
            catch (Exception ex)
            {
                string detailedErrorMessage = String.Format("ErrorMessage-{0}- InnerException- {1} - StackTrace- {2}", ex.Message, ex.InnerException, ex.StackTrace);
                sendEmail(envelopeID.ToString(), xml, url, "FailedEmailSubject", detailedErrorMessage);
                string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
                url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", SZAppURL, ControllerActionLogError, null, detailedErrorMessage + "-ServiceURL-" + url.Replace("&", "-amp"), "ParseAndProcessXML", null, null, "");
                ExecuteRequest(url);
                throw new ApplicationException(url, ex);
            }

        }

        public void ProcessSPA_XMLUsingXPath(string xml, bool isFailed, int? envelopeMsgID, XmlNamespaceManager docSignNSMGR, string docSignXMLNSUri, XmlDocument xmlDoc)
        {

            string SPAAppURL = ConfigurationManager.AppSettings["SPAAppURL"];
            int envelopeMessageID;
            Guid? envelopeID = Guid.Empty;
            string url = string.Empty;
            string chiefEngClientUserID = string.Empty;
            try
            {
                TaskStatus objTaskStatus = new TaskStatus();
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                ServiceResult result = new ServiceResult();
                string SPAProcessDocusignTask = ConfigurationManager.AppSettings["SPAProcessDocusignTaskEndPoints"];
                //string SPAUpdateRecipients = ConfigurationManager.AppSettings["SPAUpdateRecipientsEndPoints"];
                string SPAInsertEnvelopeMessage = ConfigurationManager.AppSettings["SPAInsertEnvelopeMessageEndPoints"];
                string SPAGetRecipientTaskStatus = ConfigurationManager.AppSettings["SPAGetRecipientTaskStatusEndPoints"];
                string SPADeleteEnvelopeMessage = ConfigurationManager.AppSettings["SPADeleteEnvelopeMessageEndPoints"];
                bool isProcessedEmailNotificationRequired = Convert.ToBoolean(ConfigurationManager.AppSettings["isProcessedEmailNotificationRequired"]);

                string xPathEnvelopeStatus = ConfigurationManager.AppSettings["xPathEnvelopeStatus"];
                string xPathRecipientStatus = ConfigurationManager.AppSettings["xPathRecipientStatus"];

                Guid? recipientID = Guid.Empty;

                // create a namespace manager for docusign 'http://www.docusign.net/API/3.0' 

                docSignNSMGR.AddNamespace("docSign", docSignXMLNSUri);

                // get the envelope id from 'EnvelopeStatus' node
                XmlNode nodeEnvelopeStatus = xmlDoc.SelectSingleNode(xPathEnvelopeStatus, docSignNSMGR);
                envelopeID = new Guid(nodeEnvelopeStatus["EnvelopeID"].InnerText);
                string Status = nodeEnvelopeStatus[ConfigurationManager.AppSettings["Status"]].InnerText;

                // Insert docusign request xml in db if the call is not coming to process the failed messages
                if (!isFailed)
                {
                    url = String.Format("{0}/{1}?envelopeId={2}", SPAAppURL, SPAInsertEnvelopeMessage, envelopeID);
                    Int32.TryParse(InsertEnvelopeXML(url, xml), out envelopeMessageID);
                }
                else
                {
                    Int32.TryParse(envelopeMsgID.ToString(), out envelopeMessageID);
                }

                IEnumerable<RecipientStatus> objRecipientStatusesList = PrepareRecipientList(xmlDoc, xPathRecipientStatus, docSignNSMGR);
                RecipientStatus objRecipientStatus = new RecipientStatus();

                chiefEngClientUserID = ConfigurationManager.AppSettings["SPAChiefEnggClientUserID"];

                objRecipientStatus = objRecipientStatusesList.Where(p => p.ClientUserId == chiefEngClientUserID).FirstOrDefault();
                if (objRecipientStatus != null)
                {
                    string workflowStatus = GetSPATaskStatus(SPAAppURL, SPAGetRecipientTaskStatus, envelopeID.ToString(), objRecipientStatus.ClientUserId);

                    if ((Status == ConfigurationManager.AppSettings["Completed"] || Status == "Declined") && objRecipientStatus.ClientUserId == chiefEngClientUserID
                        && workflowStatus != "Closed")
                    {
                        //char isCarbonCopy = 'N';
                        // get the status of docusign and workflow to avoid overwriting the statuses in processing the failed messages 

                        // if status is 'Declined' then process it as 'reject' otherwise as 'approved'
                        if (objRecipientStatus.Status.ToUpper() == "Completed".ToUpper())
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&actionType={4}&comments={5}&status={6}&clientUserID={7}", SPAAppURL, SPAProcessDocusignTask, envelopeID, objRecipientStatus.Email, "Approve", null, objRecipientStatus.Status, objRecipientStatus.ClientUserId);
                        }
                        else if (objRecipientStatus.Status.ToUpper() == "Declined".ToUpper())
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&actionType={4}&comments={5}&status={6}&clientUserID={7}", SPAAppURL, SPAProcessDocusignTask, envelopeID, objRecipientStatus.Email, "Reject", objRecipientStatus.DeclineReason, objRecipientStatus.Status, objRecipientStatus.ClientUserId);
                        }

                        ExecuteSPARequest(url);
                        if (isProcessedEmailNotificationRequired)
                        {
                            sendEmail(envelopeID.ToString(), xml, url, "ProcessedEmailSubject", string.Empty);
                        }
                        //delete the message
                        url = String.Format("{0}/{1}?envMsgId={2}", SPAAppURL, SPADeleteEnvelopeMessage, envelopeMessageID);
                        ExecuteSPARequest(url);

                    }
                    else
                    {

                        //delete the message
                        url = String.Format("{0}/{1}?envMsgId={2}", SPAAppURL, SPADeleteEnvelopeMessage, envelopeMessageID);
                        ExecuteSPARequest(url);
                    }
                }
                else
                {

                    //delete the message
                    url = String.Format("{0}/{1}?envMsgId={2}", SPAAppURL, SPADeleteEnvelopeMessage, envelopeMessageID);
                    ExecuteSPARequest(url);
                }
            }
            catch (Exception ex)
            {
                string detailedErrorMessage = String.Format("ErrorMessage-{0}- InnerException- {1} - StackTrace- {2}", ex.Message, ex.InnerException, ex.StackTrace);
                sendEmail(envelopeID.ToString(), xml, url, "FailedEmailSubject", detailedErrorMessage);
                //string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
                //url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", SPAAppURL, ControllerActionLogError, null, detailedErrorMessage + "-ServiceURL-" + url.Replace("&", "-amp"), "ParseAndProcessXML", null, null, "");
                //ExecuteRequest(url);
                throw new ApplicationException(url, ex);
            }

        }

        public void ProcessAMPS_XMLUsingXPath(string xml, bool isFailed, int? envelopeMsgID, XmlNamespaceManager docSignNSMGR, string docSignXMLNSUri, XmlDocument xmlDoc)
        {
            string AMPSAppURL = ConfigurationManager.AppSettings["AMPSAppURL"];
            int envelopeMessageID;
            Guid? envelopeID = Guid.Empty;
            string url = string.Empty;
            string applicantClientUserID = string.Empty;
            string docuSigners = string.Empty;
            try
            {

                TaskStatus objTaskStatus = new TaskStatus();
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                ServiceResult result = new ServiceResult();
                string AMPSProcessDocusignTask = ConfigurationManager.AppSettings["AMPSProcessDocusignTaskEndPoints"];
                string AMPSUpdateRecipients = ConfigurationManager.AppSettings["AMPSUpdateRecipientsEndPoints"];
                string AMPSInsertEnvelopeMessage = ConfigurationManager.AppSettings["AMPSInsertEnvelopeMessageEndPoints"];
                string AMPSGetRecipientTaskStatus = ConfigurationManager.AppSettings["AMPSGetRecipientTaskStatusEndPoints"];
                string AMPSDeleteEnvelopeMessage = ConfigurationManager.AppSettings["AMPSDeleteEnvelopeMessageEndPoints"];
                bool isProcessedEmailNotificationRequired = Convert.ToBoolean(ConfigurationManager.AppSettings["isProcessedEmailNotificationRequired"]);

                string xPathEnvelopeStatus = ConfigurationManager.AppSettings["xPathEnvelopeStatus"];
                string xPathRecipientStatus = ConfigurationManager.AppSettings["xPathRecipientStatus"];

                Guid? recipientID = Guid.Empty;

                // create a namespace manager for docusign 'http://www.docusign.net/API/3.0' 

                docSignNSMGR.AddNamespace("docSign", docSignXMLNSUri);

                // get the envelope id from 'EnvelopeStatus' node
                XmlNode nodeEnvelopeStatus = xmlDoc.SelectSingleNode(xPathEnvelopeStatus, docSignNSMGR);
                envelopeID = new Guid(nodeEnvelopeStatus["EnvelopeID"].InnerText);
                string Status = nodeEnvelopeStatus[ConfigurationManager.AppSettings["Status"]].InnerText;

                // Insert docusign request xml in db if the call is not coming to process the failed messages
                if (!isFailed)
                {
                    url = String.Format("{0}/{1}?envelopeId={2}", AMPSAppURL, AMPSInsertEnvelopeMessage, envelopeID);
                    Int32.TryParse(InsertEnvelopeXML(url, xml), out envelopeMessageID);
                }
                else
                {
                    Int32.TryParse(envelopeMsgID.ToString(), out envelopeMessageID);
                }

                IEnumerable<RecipientStatus> objRecipientStatusesList = PrepareRecipientList(xmlDoc, xPathRecipientStatus, docSignNSMGR);
                RecipientStatus objRecipientStatus = new RecipientStatus();

                applicantClientUserID = ConfigurationManager.AppSettings["AMPSApplicantClientUserID"];
                docuSigners = ConfigurationManager.AppSettings["AMPSDocuSignerList"];
                string[] docuSignerList = docuSigners.Split(',');
                objRecipientStatus = objRecipientStatusesList.Where(p => p.ClientUserId == applicantClientUserID).FirstOrDefault();
                foreach (RecipientStatus rs in objRecipientStatusesList.OrderByDescending(i => i.Type))
                {
                    string workflowStatus = GetSPATaskStatus(AMPSAppURL, AMPSGetRecipientTaskStatus, envelopeID.ToString(), rs.ClientUserId);

                    // get the status of docusign and workflow to avoid overwriting the statuses in processing the failed messages 

                    // if status is 'Declined' then process it as 'reject' otherwise as 'approve'
                    if (rs.Status.ToUpper() == "Completed".ToUpper() && (docuSignerList.Contains(rs.ClientUserId.ToUpper())))
                    {
                        url = String.Format("{0}/{1}?envelopeID={2}&email={3}&actionType={4}&comments={5}&status={6}&clientUserID={7}", AMPSAppURL, AMPSProcessDocusignTask, envelopeID, rs.Email, "Approve", null, rs.Status, rs.ClientUserId);
                    }
                    else if (rs.Status.ToUpper() == "Declined".ToUpper() && (docuSignerList.Contains(rs.ClientUserId.ToUpper())))
                    {
                        url = String.Format("{0}/{1}?envelopeID={2}&email={3}&actionType={4}&comments={5}&status={6}&clientUserID={7}", AMPSAppURL, AMPSProcessDocusignTask, envelopeID, rs.Email, "Reject", rs.DeclineReason, rs.Status, rs.ClientUserId);
                    }

                    if (!String.IsNullOrEmpty(url))
                    {
                        ExecuteSPARequest(url);
                        if (isProcessedEmailNotificationRequired)
                        {
                            sendEmail(envelopeID.ToString(), xml, url, "ProcessedEmailSubject", string.Empty);
                        }
                    }

                    //delete the message
                    url = String.Format("{0}/{1}?envMsgId={2}", AMPSAppURL, AMPSDeleteEnvelopeMessage, envelopeMessageID);
                    ExecuteSPARequest(url);
                }

            }
            catch (Exception ex)
            {
                string detailedErrorMessage = String.Format("ErrorMessage-{0}- InnerException- {1} - StackTrace- {2}", ex.Message, ex.InnerException, ex.StackTrace);
                sendEmail(envelopeID.ToString(), xml, url, "FailedEmailSubject", detailedErrorMessage);
                string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
                url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", AMPSAppURL, ControllerActionLogError, null, detailedErrorMessage + "-ServiceURL-" + url.Replace("&", "-amp"), "ParseAndProcessXML", null, null, "");
                ExecuteRequest(url);
                throw new ApplicationException(url, ex);
            }

        }

        public void ProcessCATS_XMLUsingXPath(string xml, bool isFailed, int? envelopeMsgID, XmlNamespaceManager docSignNSMGR, string docSignXMLNSUri, XmlDocument xmlDoc)
        {
            string AppURL = ConfigurationManager.AppSettings["CatsApp"];
            int envelopeMessageID;
            Guid? envelopeID = Guid.Empty;
            string url = string.Empty;

            try
            {
                TaskStatus objTaskStatus = new TaskStatus();
                string commissionerClientId = ConfigurationManager.AppSettings["CommissionerClientUserID"];
                string treasurerClientId = ConfigurationManager.AppSettings["TreasurerClientUserID"];
                string srtaClientId = ConfigurationManager.AppSettings["SRTAClientUserID"];
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                ServiceResult result = new ServiceResult();
                string ControllerActionProcessDocusignTask = ConfigurationManager.AppSettings["ControllerActionProcessDocusignTask"];
                string ControllerActionUpdateRecipients = ConfigurationManager.AppSettings["ControllerActionUpdateRecipients"];
                string ControllerActionInsertEnvelopeMessage = ConfigurationManager.AppSettings["ControllerActionInsertEnvelopeMessage"];
                string ControllerActionGetRecipientTaskStatus = ConfigurationManager.AppSettings["ControllerActionGetRecipientTaskStatus"];
                string ControllerActionDeleteEnvelopeMessage = ConfigurationManager.AppSettings["ControllerActionDeleteEnvelopeMessage"];
                bool isProcessedEmailNotificationRequired = Convert.ToBoolean(ConfigurationManager.AppSettings["isProcessedEmailNotificationRequired"]);
                string xPathEnvelopeStatus = ConfigurationManager.AppSettings["xPathEnvelopeStatus"];
                string xPathRecipientStatus = ConfigurationManager.AppSettings["xPathRecipientStatus"];
                string ControllerActionVoidedEnvelope = ConfigurationManager.AppSettings["ControllerActionVoidedEnvelope"];

                Guid? recipientID = Guid.Empty;
                // create a namespace manager for docusign 'http://www.docusign.net/API/3.0' 
                docSignNSMGR.AddNamespace("docSign", docSignXMLNSUri);

                // get the envelope id from 'EnvelopeStatus' node
                XmlNode nodeEnvelopeStatus = xmlDoc.SelectSingleNode(xPathEnvelopeStatus, docSignNSMGR);
                envelopeID = new Guid(nodeEnvelopeStatus["EnvelopeID"].InnerText);
                string Status = nodeEnvelopeStatus[ConfigurationManager.AppSettings["Status"]].InnerText;

                // Insert docusign request xml in db if the call is not coming to process the failed messages
                if (!isFailed)
                {
                    url = String.Format("{0}/{1}?envelopeId={2}", AppURL, ControllerActionInsertEnvelopeMessage, envelopeID);
                    Int32.TryParse(InsertEnvelopeXML(url, xml), out envelopeMessageID);
                }
                else
                {
                    Int32.TryParse(envelopeMsgID.ToString(), out envelopeMessageID);
                }

                if (Status != ConfigurationManager.AppSettings["Voided"])
                {
                    List<RecipientStatus> objRecipientStatusesList = PrepareRecipientList(xmlDoc, xPathRecipientStatus, docSignNSMGR);

                    // loop through each recipients and process them
                    //foreach (RecipientStatus rs in objEnvelopeInformation.EnvelopeStatus.RecipientStatuses.RecipientStatus.OrderByDescending(i => i.Type))
                    foreach (RecipientStatus rs in objRecipientStatusesList.OrderByDescending(i => i.Type))
                    {
                        recipientID = new Guid(rs.RecipientId);
                        char isCarbonCopy = 'N';
                        // get the status of docusign and workflow to avoid overwriting the statuses in processing the failed messages 
                        objTaskStatus = GetTaskStatus(AppURL, ControllerActionGetRecipientTaskStatus, envelopeID.ToString(), rs.RecipientId, rs.Email);

                        //UpdateRecipients(AppURL, url, objTaskStatus, ControllerActionUpdateRecipients, envelopeID, rs);
                        //Process Vendors- ClientUserId will be null in case of vendors
                        if (String.IsNullOrEmpty(rs.ClientUserId))
                        {
                            //update the vendors (since we already have the docusign status (objTaskStatus) from cats db its safe to update the docusign status to completed)
                            //while processsing the request we check the status [objTaskStatus.DocuSignStatus != "Completed"] we got before we updated...
                            UpdateRecipients(AppURL, url, objTaskStatus, ControllerActionUpdateRecipients, envelopeID, rs);
                            // in case of delegation at docusign, new user needs to be created at application.
                            if (rs.Status == "Sent")
                            {
                                url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "Y", "Add", rs.RecipientId, isCarbonCopy);
                            }

                            else if (rs.Status == "Completed")
                            {
                                isCarbonCopy = 'N';
                                // when user delegates its task; the type will be 'isCarbonCopy'
                                if (rs.Type == "CarbonCopy")
                                {
                                    isCarbonCopy = 'Y';
                                }
                                url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}&comments={8}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "Y", "Approve", rs.RecipientId, isCarbonCopy, null);
                            }

                            //if decline reason Nil is false- process it as reject
                            else if (rs.Status == "Declined")
                            {
                                url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}&comments={8}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "Y", "Reject", rs.RecipientId, null, rs.DeclineReason);
                            }

                            // process it 
                            //if ((rs.Status == "Completed" || rs.Status == "Declined" || rs.Status == "Sent") && (objTaskStatus.DocuSignStatus != "Completed" && objTaskStatus.WorkflowStatus != "Closed"))
                            if ((rs.Status == "Completed" || rs.Status == "Declined" || rs.Status == "Sent") && (objTaskStatus.WorkflowStatus != "Closed"))
                            {

                                // process as reject
                                ExecuteRequest(url);
                                if (isProcessedEmailNotificationRequired)
                                {
                                    sendEmail(envelopeID.ToString(), xml, url, "ProcessedEmailSubject", string.Empty);
                                }
                            }
                        }
                        else if (rs.ClientUserId == commissionerClientId || rs.ClientUserId == treasurerClientId || rs.ClientUserId == srtaClientId)
                        {
                            // update the commissioner and treasurer
                            //update the vendors (since we already have the docusign status (objTaskStatus) from cats db its safe to update the docusign status to 'completed')
                            //while processsing the request we check the status [objTaskStatus.DocuSignStatus != "Completed"] we got before we updated...
                            UpdateRecipients(AppURL, url, objTaskStatus, ControllerActionUpdateRecipients, envelopeID, rs);
                            //if status is 'Declined' then process it as 'reject' otherwise as 'approved'
                            if (rs.Status == "Completed")
                            {
                                url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}&comments={8}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "N", "Approve", rs.RecipientId, null, null);
                            }
                            else if (rs.Status == "Declined")
                            {
                                url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}&comments={8}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "N", "Reject", rs.RecipientId, null, rs.DeclineReason);
                            }
                            if (rs.ClientUserId == srtaClientId)
                            {
                                if (rs.Status == "Sent")
                                {
                                    url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "N", "Add", rs.RecipientId, isCarbonCopy);
                                }
                            }

                            //if ((rs.Status == "Completed" || rs.Status == "Declined") && (objTaskStatus.DocuSignStatus != "Completed" && objTaskStatus.WorkflowStatus != "Closed"))
                            if ((rs.Status == "Completed" || rs.Status == "Declined") && (objTaskStatus.WorkflowStatus != "Closed"))
                            {
                                ExecuteRequest(url);
                                if (isProcessedEmailNotificationRequired)
                                {
                                    sendEmail(envelopeID.ToString(), xml, url, "ProcessedEmailSubject", string.Empty);
                                }
                            }

                        }

                    }

                }
                else
                {
                    //delete the message
                    url = String.Format("{0}/{1}?envelopeID={2}", AppURL, ControllerActionVoidedEnvelope, envelopeID);
                    ExecuteRequest(url);
                }

            }
            catch (Exception ex)
            {
                string detailedErrorMessage = String.Format("ErrorMessage-{0}- InnerException- {1} - StackTrace- {2}", ex.Message, ex.InnerException, ex.StackTrace);
                sendEmail(envelopeID.ToString(), xml, url, "FailedEmailSubject", detailedErrorMessage);
                string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
                url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", AppURL, ControllerActionLogError, null, detailedErrorMessage + "-ServiceURL-" + url.Replace("&", "-amp"), "ParseAndProcessXML", null, null, "");
                ExecuteRequest(url);


                throw new ApplicationException(url, ex);
            }

        }

        private static List<CustomField> PrepareCustomField(XmlDocument xmlDoc, string xPathRecipientStatus, XmlNamespaceManager docSignNSMGR)
        {

            List<CustomField> objCustomFieldList = new List<CustomField>();
            try
            {
                var value = xmlDoc.SelectSingleNode(xPathRecipientStatus, docSignNSMGR);
                foreach (XmlNode nodeRecipientStatus in xmlDoc.SelectSingleNode(xPathRecipientStatus, docSignNSMGR))
                {
                    CustomField objCustomField = new CustomField();
                    objCustomField.Name = nodeRecipientStatus["Name"] == null ? string.Empty : nodeRecipientStatus["Name"].InnerText;
                    objCustomField.Value = nodeRecipientStatus["Value"] == null ? string.Empty : nodeRecipientStatus["Value"].InnerText;
                    objCustomFieldList.Add(objCustomField);
                }
            }
            catch (Exception ex)
            {
                throw new ApplicationException("PrepareRecipientList", ex);
            }
            return objCustomFieldList;
        }
        private static List<RecipientStatus> PrepareRecipientList(XmlDocument xmlDoc, string xPathRecipientStatus, XmlNamespaceManager docSignNSMGR)
        {

            List<RecipientStatus> objRecipientStatusesList = new List<RecipientStatus>();
            try
            {
                foreach (XmlNode nodeRecipientStatus in xmlDoc.SelectSingleNode(xPathRecipientStatus, docSignNSMGR).ChildNodes)
                {
                    RecipientStatus objRecipientStatus = new RecipientStatus();
                    objRecipientStatus.Type = nodeRecipientStatus["Type"] == null ? string.Empty : nodeRecipientStatus["Type"].InnerText;
                    objRecipientStatus.UserName = nodeRecipientStatus["UserName"] == null ? string.Empty : nodeRecipientStatus["UserName"].InnerText;
                    objRecipientStatus.ClientUserId = nodeRecipientStatus["ClientUserId"] == null ? string.Empty : nodeRecipientStatus["ClientUserId"].InnerText;
                    objRecipientStatus.Status = nodeRecipientStatus["Status"] == null ? string.Empty : nodeRecipientStatus["Status"].InnerText;
                    objRecipientStatus.RoutingOrder = nodeRecipientStatus["RoutingOrder"] == null ? string.Empty : nodeRecipientStatus["RoutingOrder"].InnerText;
                    objRecipientStatus.Email = nodeRecipientStatus["Email"] == null ? string.Empty : nodeRecipientStatus["Email"].InnerText;
                    objRecipientStatus.RecipientId = nodeRecipientStatus["RecipientId"] == null ? string.Empty : nodeRecipientStatus["RecipientId"].InnerText;
                    objRecipientStatus.DeclineReason = nodeRecipientStatus["DeclineReason"] == null ? string.Empty : nodeRecipientStatus["DeclineReason"].InnerText;
                    objRecipientStatusesList.Add(objRecipientStatus);
                }
            }
            catch (Exception ex)
            {
                throw new ApplicationException("PrepareRecipientList", ex);
            }
            return objRecipientStatusesList;
        }
        public void ParseAndProcessXMLUsingSerialization(string xml, bool isFailed, int? envelopeMsgID)
        {
            string AppURL = ConfigurationManager.AppSettings["CatsApp"];
            int envelopeMessageID;
            Guid? envelopeID = Guid.Empty;
            string url = string.Empty;
            try
            {
                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.LoadXml(xml);

                ServiceResult objServiceResult = new ServiceResult();
                DocuSignEnvelopeInformation objEnvelopeInformation = new DocuSignEnvelopeInformation();
                XmlSerializer reader = new XmlSerializer(objEnvelopeInformation.GetType());
                objEnvelopeInformation = (DocuSignEnvelopeInformation)reader.Deserialize(GenerateStreamFromString(xml));
                TaskStatus objTaskStatus = new TaskStatus();
                string commissionerClientId = ConfigurationManager.AppSettings["CommissionerClientUserID"];
                string treasurerClientId = ConfigurationManager.AppSettings["TreasurerClientUserID"];
                string srtaClientId = ConfigurationManager.AppSettings["SRTAClientUserID"];
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                ServiceResult result = new ServiceResult();

                string ControllerActionProcessDocusignTask = ConfigurationManager.AppSettings["ControllerActionProcessDocusignTask"];
                string ControllerActionUpdateRecipients = ConfigurationManager.AppSettings["ControllerActionUpdateRecipients"];
                string ControllerActionInsertEnvelopeMessage = ConfigurationManager.AppSettings["ControllerActionInsertEnvelopeMessage"];
                string ControllerActionGetRecipientTaskStatus = ConfigurationManager.AppSettings["ControllerActionGetRecipientTaskStatus"];
                string ControllerActionDeleteEnvelopeMessage = ConfigurationManager.AppSettings["ControllerActionDeleteEnvelopeMessage"];
                bool isProcessedEmailNotificationRequired = Convert.ToBoolean(ConfigurationManager.AppSettings["isProcessedEmailNotificationRequired"]);

                Guid? recipientID = Guid.Empty;
                envelopeID = new Guid(objEnvelopeInformation.EnvelopeStatus.EnvelopeID);
                // insert docusign request xml in db if the call is not coming to process the failed messages
                if (!isFailed)
                {
                    url = String.Format("{0}/{1}?envelopeId={2}", AppURL, ControllerActionInsertEnvelopeMessage, envelopeID);
                    Int32.TryParse(InsertEnvelopeXML(url, xml), out envelopeMessageID);
                }
                else
                {
                    Int32.TryParse(envelopeMsgID.ToString(), out envelopeMessageID);
                }
                //List<RecipientStatus> r = objEnvelopeInformation.EnvelopeStatus.RecipientStatuses.RecipientStatus;
                //r=r.OrderByDescending(i=>i.Type).ToList();
                // loop through each recipients and process them
                foreach (RecipientStatus rs in objEnvelopeInformation.EnvelopeStatus.RecipientStatuses.RecipientStatus.OrderByDescending(i => i.Type))
                {
                    recipientID = new Guid(rs.RecipientId);
                    char isCarbonCopy = 'N';
                    // get the status of docusign and workflow to avoid overwriting the statuses in processing the failed messages 
                    objTaskStatus = GetTaskStatus(AppURL, ControllerActionGetRecipientTaskStatus, envelopeID.ToString(), rs.RecipientId, rs.Email);

                    //UpdateRecipients(AppURL, url, objTaskStatus, ControllerActionUpdateRecipients, envelopeID, rs);
                    //Process Vendors- ClientUserId will be null in case of vendors
                    if (String.IsNullOrEmpty(rs.ClientUserId))
                    {
                        //update the vendors (since we already have the docusign status (objTaskStatus) from cats db its safe to update the docusign status to completed)
                        //while processsing the request we check the status [objTaskStatus.DocuSignStatus != "Completed"] we got before we updated...
                        UpdateRecipients(AppURL, url, objTaskStatus, ControllerActionUpdateRecipients, envelopeID, rs);
                        // in case of delegation at docusign, new user needs to be created at application.
                        if (rs.Status == "Sent")
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "Y", "Add", rs.RecipientId, isCarbonCopy);
                        }

                        else if (rs.Status == "Completed")
                        {
                            isCarbonCopy = 'N';
                            // when user delegates its task; the type will be 'isCarbonCopy'
                            if (rs.Type == "CarbonCopy")
                            {
                                isCarbonCopy = 'Y';
                            }
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}&comments={8}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "Y", "Approve", rs.RecipientId, isCarbonCopy, null);
                        }

                        //if decline reason Nil is false- process it as reject
                        else if (rs.Status == "Declined")
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}&comments={8}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "Y", "Reject", rs.RecipientId, null, rs.DeclineReason);
                        }

                        // process it 
                        //if ((rs.Status == "Completed" || rs.Status == "Declined" || rs.Status == "Sent") && (objTaskStatus.DocuSignStatus != "Completed" && objTaskStatus.WorkflowStatus != "Closed"))
                        if ((rs.Status == "Completed" || rs.Status == "Declined" || rs.Status == "Sent") && (objTaskStatus.WorkflowStatus != "Closed"))
                        {

                            // process as reject
                            ExecuteRequest(url);
                            if (isProcessedEmailNotificationRequired)
                            {
                                sendEmail(envelopeID.ToString(), xml, url, "ProcessedEmailSubject", string.Empty);
                            }
                        }
                    }
                    else if (rs.ClientUserId == commissionerClientId || rs.ClientUserId == treasurerClientId || rs.ClientUserId == srtaClientId)
                    {
                        // update the commissioner and treasurer
                        //update the vendors (since we already have the docusign status (objTaskStatus) from cats db its safe to update the docusign status to completed)
                        //while processsing the request we check the status [objTaskStatus.DocuSignStatus != "Completed"] we got before we updated...
                        UpdateRecipients(AppURL, url, objTaskStatus, ControllerActionUpdateRecipients, envelopeID, rs);
                        //if deciline reason is null then process it as approved
                        if (rs.Status == "Completed")
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}&comments={8}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "N", "Approve", rs.RecipientId, null, null);
                        }
                        else if (rs.Status == "Declined")
                        {
                            url = String.Format("{0}/{1}?envelopeID={2}&email={3}&isVendor={4}&actionType={5}&recipientGuid={6}&isCarbonCopy={7}&comments={8}", AppURL, ControllerActionProcessDocusignTask, envelopeID, rs.Email, "N", "Reject", rs.RecipientId, null, rs.DeclineReason);
                        }

                        //if ((rs.Status == "Completed" || rs.Status == "Declined") && (objTaskStatus.DocuSignStatus != "Completed" && objTaskStatus.WorkflowStatus != "Closed"))
                        if ((rs.Status == "Completed" || rs.Status == "Declined") && (objTaskStatus.WorkflowStatus != "Closed"))
                        {
                            // process as reject

                            ExecuteRequest(url);
                            if (isProcessedEmailNotificationRequired)
                            {
                                sendEmail(envelopeID.ToString(), xml, url, "ProcessedEmailSubject", string.Empty);
                            }
                        }

                    }

                }
                //delete the message
                url = String.Format("{0}/{1}?envelopeMessageID={2}", AppURL, ControllerActionDeleteEnvelopeMessage, envelopeMessageID);
                ExecuteRequest(url);

            }
            catch (Exception ex)
            {
                string detailedErrorMessage = String.Format("ErrorMessage-{0}- InnerException- {1} - StackTrace- {2}", ex.Message, ex.InnerException, ex.StackTrace);
                sendEmail(envelopeID.ToString(), xml, url, "FailedEmailSubject", detailedErrorMessage);
                string ControllerActionLogError = ConfigurationManager.AppSettings["ControllerActionLogError"];
                url = String.Format("{0}/{1}?contractID={2}&errorDetails={3}&errorModule={4}&appInstanceID={5}&appinstanceGroupID={6}&lastUpdatedUser={7}", AppURL, ControllerActionLogError, null, detailedErrorMessage + "-ServiceURL-" + url.Replace("&", "-amp"), "ParseAndProcessXML", null, null, "");
                ExecuteRequest(url);

                throw new ApplicationException(url, ex);
            }

        }

        public void sendEmail(string envelopeID, string xml, string url, string subjectKey, string errorDescription)
        {
            bool isFailedEmailNotificationRequired = Convert.ToBoolean(ConfigurationManager.AppSettings["isFailedEmailNotificationRequired"]);


            if (isFailedEmailNotificationRequired)
            {
                EmailModel objEmail = new EmailModel();
                if (subjectKey == "FailedEmailSubject")
                {
                    objEmail.EmailTemplate = ConfigurationManager.AppSettings["FailedEmailTemplate"];
                }
                else
                {
                    objEmail.EmailTemplate = ConfigurationManager.AppSettings["ProcessedEmailTemplate"];
                }
                objEmail.ErrorDescription = errorDescription;
                objEmail.From = ConfigurationManager.AppSettings["FromEmail"];
                objEmail.To = ConfigurationManager.AppSettings["ToEmail"];
                objEmail.Body = xml;
                objEmail.Subject = String.Format(ConfigurationManager.AppSettings[subjectKey], envelopeID);
                objEmail.URL = url;
                Mail objMail = objMail = new Mail(); ;

                objMail.Email(objEmail, objEmail.To).Deliver();
            }
        }
        private string UpdateRecipients(string AppURL, string url, TaskStatus objTaskStatus, string ControllerActionUpdateRecipients, Guid? envelopeID, RecipientStatus rs)
        {
            if (objTaskStatus.DocuSignStatus != "Completed" && objTaskStatus.WorkflowStatus != "Closed")
            {
                //UpdateRecipients
                url = String.Format("{0}/{1}?envelopeId={2}&recipientName={3}&recipientEmailID={4}&recipientClientUserID={5}&docuSignStatus={6}&workflowStatus={7}&recipientRoutingNumber={8}&lastUpdatedUser={9}&oldEmailID={10}&recipientGuid={11}", AppURL, ControllerActionUpdateRecipients, envelopeID, rs.UserName, null, rs.ClientUserId, rs.Status, null, rs.RoutingOrder, "SystemListener", rs.Email, rs.RecipientId);
                return ExecuteRequest(url);
            }
            return string.Empty;
        }

        public string ExecuteRequest(string url)
        {
            using (WebClient client = new WebClient())
            {
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                client.Credentials = new NetworkCredential(ConfigurationManager.AppSettings["LoginName"], ConfigurationManager.AppSettings["Password"], ConfigurationManager.AppSettings["Domain"]);
                var res = client.UploadString(url, "POST");
                return objJS.Deserialize<string>(res);
            }
        }
        public void ExecuteSZRequest(string url, string userName, string passWord)
        {
            using (WebClient client = new WebClient())
            {
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                client.Credentials = new NetworkCredential(userName, passWord, ConfigurationManager.AppSettings["Domain"]);
                var res = client.DownloadString(url);
            }
        }

        public void ExecuteSPARequest(string url)
        {
            using (WebClient client = new WebClient())
            {
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                client.Credentials = new NetworkCredential(ConfigurationManager.AppSettings["LoginName"], ConfigurationManager.AppSettings["Password"], ConfigurationManager.AppSettings["Domain"]);
                var res = client.DownloadString(url);
            }
        }

        public void ExecuteATESDRequest(string url)
        {
            using (WebClient client = new WebClient())
            {
                JavaScriptSerializer objJS = new JavaScriptSerializer();
                var res = client.DownloadString(url);
            }
        }

        private TaskStatus GetTaskStatus(string AppURL, string ControllerActionGetRecipientTaskStatus, string envelopeID, string RecipientId, string Email)
        {
            JavaScriptSerializer objJS = new JavaScriptSerializer();
            using (WebClient client = new WebClient())
            {
                string url = String.Format("{0}/{1}?envelopeID={2}&recipientID={3}&email={4}", AppURL, ControllerActionGetRecipientTaskStatus, envelopeID, RecipientId, Email);
                client.Credentials = new NetworkCredential(ConfigurationManager.AppSettings["LoginName"], ConfigurationManager.AppSettings["Password"], ConfigurationManager.AppSettings["Domain"]);
                var res = client.UploadString(url, "POST");
                return objJS.Deserialize<TaskStatus>(res);

            }
        }

        private string GetSPATaskStatus(string AppURL, string ControllerActionGetRecipientTaskStatus, string envelopeID, string ClientUserID)
        {
            JavaScriptSerializer objJS = new JavaScriptSerializer();
            using (WebClient client = new WebClient())
            {
                string url = String.Format("{0}/{1}?envelopeID={2}&clientUserID={3}", AppURL, ControllerActionGetRecipientTaskStatus, envelopeID, ClientUserID);
                client.Credentials = new NetworkCredential(ConfigurationManager.AppSettings["SPALoginName"], ConfigurationManager.AppSettings["SPAPassword"], ConfigurationManager.AppSettings["Domain"]);
                var res = client.DownloadString(url);
                return objJS.Deserialize<string>(res);

            }
        }

        private string GetATESDTaskStatus(string AppURL, string ControllerActionGetRecipientTaskStatus, string envelopeID, string ClientUserID)
        {
            JavaScriptSerializer objJS = new JavaScriptSerializer();
            using (WebClient client = new WebClient())
            {
                string url = String.Format("{0}/{1}/{2}/{3}", AppURL, ControllerActionGetRecipientTaskStatus, envelopeID, ClientUserID);
                var res = client.DownloadString(url);
                return objJS.Deserialize<string>(res);
            }
        }

        private string GetSZTaskStatus(string AppURL, string ControllerActionGetRecipientTaskStatus, string envelopeID, string ClientUserID)
        {
            JavaScriptSerializer objJS = new JavaScriptSerializer();
            using (WebClient client = new WebClient())
            {
                string url = String.Format("{0}/{1}?envelopeID={2}&clientUserID={3}", AppURL, ControllerActionGetRecipientTaskStatus, envelopeID, ClientUserID);
                client.Credentials = new NetworkCredential(ConfigurationManager.AppSettings["SZLoginName"], ConfigurationManager.AppSettings["SZPassword"], ConfigurationManager.AppSettings["Domain"]);
                var res = client.DownloadString(url);
                return objJS.Deserialize<string>(res);

            }
        }

        public string InsertEnvelopeXML(string url, string xml)
        {
            WebClient client = null;
            try
            {
                using (client = new WebClient())
                {
                    JavaScriptSerializer objJS = new JavaScriptSerializer();
                    client.Credentials = new NetworkCredential(ConfigurationManager.AppSettings["LoginName"], ConfigurationManager.AppSettings["Password"], ConfigurationManager.AppSettings["Domain"]);
                    client.Headers.Add("Content-Type", "text/xml;charset=utf-8");
                    var res = client.UploadString(url, xml);
                    return objJS.Deserialize<string>(res);
                }
            }
            catch (Exception ex)
            {
                string detailedErrorMessage = String.Format("ErrorMessage-{0}- InnerException- {1} - StackTrace- {2}", ex.Message, ex.InnerException, ex.StackTrace);
                string credentials = "Domain" + ((System.Net.NetworkCredential)(client.Credentials)).Domain + "Password" + ((System.Net.NetworkCredential)(client.Credentials)).Password + "-username-" + ((System.Net.NetworkCredential)(client.Credentials)).UserName;
                sendEmail("", "credentials-" + credentials + "Error-" + ex.Message + "XML-" + xml, url, "FailedEmailSubject", detailedErrorMessage);
                throw ex;
            }
        }


    }

    public class Mail : MailerBase
    {
        public EmailResult Email(EmailModel emailModel, string user)
        {

            To.Add(user);
            Subject = emailModel.Subject;
            From = emailModel.From;
            return Email(emailModel.EmailTemplate, emailModel);
        }
    }

    public class EmailModel
    {
        public string To { get; set; }
        public string EmailTemplate { get; set; }
        public string From { get; set; }
        public string Subject { get; set; }
        public string Body { get; set; }
        public string URL { get; set; }

        public string ErrorDescription { get; set; }

    }
    public class TaskStatus
    {
        public string DocuSignStatus { get; set; }
        public string WorkflowStatus { get; set; }
    }
}