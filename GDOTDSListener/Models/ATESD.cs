using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.Entity.Validation;
using System.Linq;
using System.Net.Mail;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace GDOTDSListener.Models
{

    public class ATESD
    {

        string nodeEnvelope = "EnvelopeStatus";
        string docSignXMLNSUri = ConfigurationManager.AppSettings["docSignXMLNSUri"];
        string ATESDCreatedBy = string.Empty;
        string ATESDLastUpdatedBy = string.Empty;
        string logTraceText = string.Empty;
        string envelopeID = string.Empty;
        List<ATESD_APPLICATION_CONFIG> _listATESDConfig = new List<ATESD_APPLICATION_CONFIG>();
        public ATESD()
        {
            ATESDCreatedBy = string.IsNullOrEmpty(ATESDCreatedBy)? GetConfigValue("ATESDCreatedBy"): ATESDCreatedBy;
            ATESDLastUpdatedBy = string.IsNullOrEmpty(ATESDLastUpdatedBy) ? GetConfigValue("ATESDLastUpdatedBy") : ATESDCreatedBy;
        }
        public void ProcessATSED(string xml, XmlNamespaceManager docSignNSMGR, List<ATESD_APPLICATION_CONFIG> listATESDConfig)
        {
            _listATESDConfig = listATESDConfig;
            XDocument xdoc = new XDocument();
            XNamespace ns = docSignXMLNSUri;
            logTraceText = "ProcessATSED-1";
            try
            {
                xdoc = XDocument.Parse(xml);
                envelopeID = xdoc.Root.Elements(ns + nodeEnvelope).ToList().Select(xa => xa.Element(ns + "EnvelopeID").Value).FirstOrDefault().ToUpper();
                InsertXMLFile(xml);

                using (GPASEntities db = new GPASEntities())
                {
                    var recordCount = db.ATESD_PERMIT_ENVELOPE.Where(x => x.ENVELOPE_ID.ToUpper() == envelopeID.ToUpper()).ToList().Count();

                    ATESD_PERMIT_ENVELOPE objPermitEnvelop = new ATESD_PERMIT_ENVELOPE();
                    List<ATESD_PERMIT_ENVELOP_RECIPIENT> listPermitEnvelopeRecipient = new List<ATESD_PERMIT_ENVELOP_RECIPIENT>();
                    
                    objPermitEnvelop.ENVELOPE_ID = envelopeID.ToUpper();
                    objPermitEnvelop.CREATED_BY = ATESDCreatedBy;
                    objPermitEnvelop.LAST_UPDATED_BY = ATESDLastUpdatedBy;
                    string emailID = string.Empty;
                    listPermitEnvelopeRecipient = extractXMLData(xdoc, ns, ref objPermitEnvelop);
                    if (!String.IsNullOrEmpty(objPermitEnvelop.SCHOOL_NAME))
                    {
                        if (xdoc.Root.Elements(ns + nodeEnvelope).ToList().Select(xa => xa.Element(ns + "Email")).ToList()[0] != null)
                        {
                            emailID = xdoc.Root.Elements(ns + nodeEnvelope).ToList().Select(xa => xa.Element(ns + "Email").Value).FirstOrDefault().ToUpper();
                        }
                        UpdateXMLFile(objPermitEnvelop.SCHOOL_NAME, objPermitEnvelop.GDOT_DISTRICT, emailID);
                        if (recordCount == 0)
                        {
                            logTraceText = $"{logTraceText} -recordCount=0 -2";
                            CreatePermitEnvelope(objPermitEnvelop);
                        }
                        else
                        {
                            logTraceText = $"{logTraceText} -recordCount>0 -2";
                            objPermitEnvelop = UpdatePermitEnvelope(objPermitEnvelop);
                        }
                        foreach (ATESD_PERMIT_ENVELOP_RECIPIENT objPermitEnvelopeRecipient in listPermitEnvelopeRecipient)
                        {
                            var recordCountRecipient = db.ATESD_PERMIT_ENVELOP_RECIPIENT.Where(x => x.ENVELOPE_ID.ToUpper() == envelopeID.ToUpper() &&
                                                         x.ENVELOPE_RECIPIENT_ID.ToUpper() == objPermitEnvelopeRecipient.ENVELOPE_RECIPIENT_ID.ToUpper()).ToList().Count();
                            if (recordCountRecipient == 0)
                            {
                                CreatePermitRecipient(objPermitEnvelopeRecipient, envelopeID);
                            }
                            else
                            {
                                UpdatePermitEnvelopeRecipient(objPermitEnvelopeRecipient); 
                            }
                        }
                        if (String.IsNullOrEmpty(objPermitEnvelop.IS_INITAL_WORKFLOW_EMAIL_SENT) || (objPermitEnvelop.IS_INITAL_WORKFLOW_EMAIL_SENT != null && objPermitEnvelop.IS_INITAL_WORKFLOW_EMAIL_SENT.ToUpper() == "N"))
                        {
                            string schoolName = objPermitEnvelop.SCHOOL_NAME;
                            var recipient1 = listPermitEnvelopeRecipient.Where(x => x.SIGNING_ORDER == "1").FirstOrDefault();
                            var recipient2 = listPermitEnvelopeRecipient.Where(x => x.SIGNING_ORDER == "2").FirstOrDefault();

                            string subject = GetConfigValue("SubmissionEmailSubject");
                            string emailBody = GetConfigValue("SubmissionEmail");
                            string DPEPhoneNumber= GetConfigValue(recipient2.RECIPIENT_EMAIL);
                            sendEmail(schoolName, objPermitEnvelop.GDOT_DISTRICT, recipient2.RECIPIENT_NAME, recipient2.RECIPIENT_EMAIL, subject, emailBody, recipient1.RECIPIENT_EMAIL, envelopeID,DPEPhoneNumber);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage(ex, "Process ATSED");
            }

        }

        public string GetConfigValue(string keyName)
        {
            string keyValue = string.Empty;
            try
            {
                if(_listATESDConfig==null || _listATESDConfig.Count ==0)
                {
                    using (GPASEntities db = new GPASEntities())
                    {
                        _listATESDConfig = db.ATESD_APPLICATION_CONFIG.Where(x=>x.STATUS.ToUpper()=="A").ToList();
                    }
                }
                var result = _listATESDConfig.Where(x => x.NAME == keyName).FirstOrDefault();
                if (result != null)
                {
                    keyValue = result.VALUE;
                }
            }
            catch (Exception ex)
            {
                logTraceText = $"{logTraceText}-keyName-{keyName}";
                LogMessage(ex, "GetConfigValue", logTraceText);
            }
            return keyValue;
        }

        private List<ATESD_PERMIT_ENVELOP_RECIPIENT> extractXMLData(XDocument xdoc, XNamespace ns, ref ATESD_PERMIT_ENVELOPE objPermitEnvelope)
        {
            string nodeRecipientStatuses = "RecipientStatuses";
            string nodeTabStatuses = "TabStatuses";
            ATESD_PERMIT_ENVELOP_RECIPIENT objPermitEnvelopeRecipient = null;
            List<ATESD_PERMIT_ENVELOP_RECIPIENT> listPermitEnvelopeRecipient = new List<ATESD_PERMIT_ENVELOP_RECIPIENT>();
            logTraceText = $"{logTraceText} -GetRecipientData -3";
            try
            {
                foreach (XElement element in xdoc.Descendants(ns + nodeRecipientStatuses).Elements())
                {
                    objPermitEnvelopeRecipient = new ATESD_PERMIT_ENVELOP_RECIPIENT();
                    objPermitEnvelopeRecipient.CREATED_BY = ATESDCreatedBy;
                    objPermitEnvelopeRecipient.LAST_UPDATED_BY = ATESDLastUpdatedBy;
                    objPermitEnvelopeRecipient.RECIPIENT_TYPE = element.Element(ns + "Type").Value;
                    objPermitEnvelopeRecipient.RECIPIENT_EMAIL = element.Element(ns + "Email").Value;
                    objPermitEnvelopeRecipient.RECIPIENT_NAME = element.Element(ns + "UserName").Value;
                    objPermitEnvelopeRecipient.STATUS = element.Element(ns + "Status").Value;
                    objPermitEnvelopeRecipient.SIGNING_ORDER = element.Element(ns + "RoutingOrder").Value;
                    objPermitEnvelopeRecipient.ENVELOPE_ID = objPermitEnvelope.ENVELOPE_ID.ToUpper();
                    objPermitEnvelopeRecipient.SIGNED_DATE = element.Element(ns + "Signed") == null ? null : element.Element(ns + "Signed").Value;
                    objPermitEnvelopeRecipient.RECEIVED_DATE = element.Element(ns + "Sent") == null ? null : element.Element(ns + "Sent").Value; ;
                    objPermitEnvelopeRecipient.ENVELOPE_RECIPIENT_ID = element.Element(ns + "RecipientId").Value.ToUpper();
                    if (element.Element(ns + "DeclineReason") != null && element.Element(ns + "DeclineReason").Value != string.Empty)
                    {
                        objPermitEnvelopeRecipient.DECLINED_DATE = element.Element(ns + "Declined") == null ? null : element.Element(ns + "Declined").Value;
                        objPermitEnvelopeRecipient.DECLINED_REASON = element.Element(ns + "DeclineReason") == null ? null : element.Element(ns + "DeclineReason").Value;
                    }

                    listPermitEnvelopeRecipient.Add(objPermitEnvelopeRecipient);
                }
                foreach (XElement el in xdoc.Descendants(ns + nodeTabStatuses).Elements())
                {
                    if (el.Element(ns + "TabLabel") != null)
                    {
                        if (el.Element(ns + "TabLabel").Value == "txtCollaboration")
                        {
                            objPermitEnvelope.COLLABORATION_FIELD = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtUSHighwayNo")
                        {
                            objPermitEnvelope.US_HIGHWAY_NUMBER = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtGDOTPermitNo")
                        {
                            objPermitEnvelope.GDOT_PERMIT_NO = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtSchoolName")
                        {
                            objPermitEnvelope.SCHOOL_NAME = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtSchoolPhone")
                        {
                            objPermitEnvelope.SCHOOL_PHONE = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtGovtAuth")
                        {
                            objPermitEnvelope.GOVT_AUTHORITY = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtGovtAuthPhone")
                        {
                            objPermitEnvelope.GOVT_AUTHORITY_PHONE = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtAddress")
                        {
                            objPermitEnvelope.ADDRESS = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtCityState")
                        {
                            objPermitEnvelope.CITY_STATE = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtZipCode")
                        {
                            objPermitEnvelope.ZIP_CODE = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtStateHighwayNo")
                        {
                            objPermitEnvelope.STATE_HIGHWAY_NUMBER = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtCityLimits")
                        {
                            objPermitEnvelope.CITY_LIMITS = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtCounty")
                        {
                            objPermitEnvelope.COUNTY = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtPermitReqDate")
                        {
                            if (!String.IsNullOrEmpty(el.Element(ns + "TabValue").Value))
                            {
                                objPermitEnvelope.PERMIT_REQUEST_DATE = Convert.ToDateTime(el.Element(ns + "TabValue").Value);
                            }
                        }
                        else if (el.Element(ns + "TabLabel").Value == "ddlGDOTDistricts")
                        {
                            objPermitEnvelope.GDOT_DISTRICT = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtGDOTSTHwy")
                        {
                            objPermitEnvelope.GDOT_ST_HIGHWAY_NUMBER = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtGDOTLocalRd")
                        {
                            objPermitEnvelope.GDOT_LOCAL_ROAD = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtGDOTMilePost")
                        {
                            objPermitEnvelope.GDOT_MILEPOST_NO = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtGDOTCounty")
                        {
                            objPermitEnvelope.GDOT_COUNTY = el.Element(ns + "TabValue").Value;
                        }
                        else if (el.Element(ns + "TabLabel").Value == "txtGDOTDPEName" && el.Element(ns + "TabValue")!=null && !String.IsNullOrEmpty(el.Element(ns + "TabValue").Value))
                        {
                            listPermitEnvelopeRecipient.Where(x => x.SIGNING_ORDER == "2").FirstOrDefault().RECIPIENT_NAME = el.Element(ns + "TabValue").Value;
                        }
                    }
                }
                if (xdoc.Root.Elements(ns + nodeEnvelope).ToList().Select(xa => xa.Element(ns + "Completed")).ToList()[0] != null)
                {
                    objPermitEnvelope.PERMIT_APPROVAL_DATE = xdoc.Root.Elements(ns + nodeEnvelope).ToList().Select(xa => xa.Element(ns + "Completed").Value).FirstOrDefault();
                }
                objPermitEnvelope.PERMIT_CREATE_DATE = xdoc.Root.Elements(ns + nodeEnvelope)
                                                            .ToList().Select(xa => xa.Element(ns + "Created").Value).FirstOrDefault();

                objPermitEnvelope.WORKFLOW_BEGIN_DATE = listPermitEnvelopeRecipient.Where(x => x.SIGNING_ORDER == "1").FirstOrDefault().SIGNED_DATE;

                objPermitEnvelope.INITIAL_WORKFLOW_EMAIL_SUBJECT = xdoc.Root.Elements(ns + nodeEnvelope).ToList()
                                                        .Select(xa => xa.Element(ns + "Subject").Value).FirstOrDefault();
                objPermitEnvelope.ENVELOPE_STATUS = xdoc.Root.Elements(ns + nodeEnvelope).ToList()
                                                        .Select(xa => xa.Element(ns + "Status").Value).FirstOrDefault();
                if(objPermitEnvelope.ENVELOPE_STATUS== "Voided")
                {
                    objPermitEnvelope.VOIDED_BY = xdoc.Root.Elements(ns + nodeEnvelope).ToList()
                                                        .Select(xa => xa.Element(ns + "UserName").Value).FirstOrDefault();
                    objPermitEnvelope.VOIDED_REASON = xdoc.Root.Elements(ns + nodeEnvelope).ToList()
                                                        .Select(xa => xa.Element(ns + "VoidReason").Value).FirstOrDefault();
                }
            }
            catch (Exception ex)
            {
                LogMessage(ex, "GetRecipientData");
            }
            return listPermitEnvelopeRecipient;
        }
        public void CreatePermitEnvelope(ATESD_PERMIT_ENVELOPE objPermitEnvelope)
        {
            try
            {
                logTraceText = $"{logTraceText} -CreatePermitEnvelope -4";
                using (GPASEntities db = new GPASEntities())
                {
                    ATESD_PERMIT_ENVELOPE dbPermitEnvelope = new ATESD_PERMIT_ENVELOPE();

                    dbPermitEnvelope.ENVELOPE_ID = objPermitEnvelope.ENVELOPE_ID;
                    dbPermitEnvelope.GDOT_PERMIT_NO = objPermitEnvelope.GDOT_PERMIT_NO;
                    dbPermitEnvelope.SCHOOL_NAME = objPermitEnvelope.SCHOOL_NAME;
                    dbPermitEnvelope.SCHOOL_PHONE = objPermitEnvelope.SCHOOL_PHONE;
                    dbPermitEnvelope.GOVT_AUTHORITY = objPermitEnvelope.GOVT_AUTHORITY;
                    dbPermitEnvelope.GOVT_AUTHORITY_PHONE = objPermitEnvelope.GOVT_AUTHORITY_PHONE;
                    dbPermitEnvelope.ADDRESS = objPermitEnvelope.ADDRESS;
                    dbPermitEnvelope.CITY_STATE = objPermitEnvelope.CITY_STATE;
                    dbPermitEnvelope.ZIP_CODE = objPermitEnvelope.ZIP_CODE;
                    dbPermitEnvelope.STATE_HIGHWAY_NUMBER = objPermitEnvelope.STATE_HIGHWAY_NUMBER;
                    dbPermitEnvelope.US_HIGHWAY_NUMBER = objPermitEnvelope.US_HIGHWAY_NUMBER;
                    dbPermitEnvelope.CITY_LIMITS = objPermitEnvelope.CITY_LIMITS;
                    dbPermitEnvelope.COUNTY = objPermitEnvelope.COUNTY;
                    dbPermitEnvelope.PERMIT_REQUEST_DATE = objPermitEnvelope.PERMIT_REQUEST_DATE;
                    dbPermitEnvelope.PERMIT_APPROVAL_DATE = objPermitEnvelope.PERMIT_APPROVAL_DATE;
                    dbPermitEnvelope.GDOT_DISTRICT = objPermitEnvelope.GDOT_DISTRICT;
                    dbPermitEnvelope.GDOT_ST_HIGHWAY_NUMBER = objPermitEnvelope.GDOT_ST_HIGHWAY_NUMBER;
                    dbPermitEnvelope.GDOT_LOCAL_ROAD = objPermitEnvelope.GDOT_LOCAL_ROAD;
                    dbPermitEnvelope.GDOT_MILEPOST_NO = objPermitEnvelope.GDOT_MILEPOST_NO;
                    dbPermitEnvelope.GDOT_COUNTY = objPermitEnvelope.GDOT_COUNTY;
                    dbPermitEnvelope.COLLABORATION_FIELD = objPermitEnvelope.COLLABORATION_FIELD;
                    dbPermitEnvelope.PERMIT_CREATE_DATE = objPermitEnvelope.PERMIT_CREATE_DATE;
                    dbPermitEnvelope.WORKFLOW_BEGIN_DATE = objPermitEnvelope.WORKFLOW_BEGIN_DATE;
                    dbPermitEnvelope.IS_INITAL_WORKFLOW_EMAIL_SENT = objPermitEnvelope.IS_INITAL_WORKFLOW_EMAIL_SENT;
                    dbPermitEnvelope.INITIAL_WORKFLOW_EMAIL_SUBJECT = objPermitEnvelope.INITIAL_WORKFLOW_EMAIL_SUBJECT;
                    dbPermitEnvelope.ENVELOPE_STATUS = objPermitEnvelope.ENVELOPE_STATUS;
                    dbPermitEnvelope.CREATED_DATE = DateTime.Now;
                    dbPermitEnvelope.LAST_UPDATED_DATE = DateTime.Now;
                    dbPermitEnvelope.CREATED_BY = objPermitEnvelope.CREATED_BY;
                    dbPermitEnvelope.LAST_UPDATED_BY = objPermitEnvelope.LAST_UPDATED_BY;
                    dbPermitEnvelope.IS_INITAL_WORKFLOW_EMAIL_SENT = "N";
                    dbPermitEnvelope.VOIDED_BY = objPermitEnvelope.VOIDED_BY;
                    dbPermitEnvelope.VOIDED_REASON = objPermitEnvelope.VOIDED_REASON;
                    db.ATESD_PERMIT_ENVELOPE.Add(dbPermitEnvelope);
                    db.SaveChanges();
                }
            }
            catch (DbEntityValidationException e)
            {
                foreach (var eve in e.EntityValidationErrors)
                {
                    LogMessage(null, "CreatePermitEnvelope", eve.Entry.Entity.GetType().Name + eve.Entry.State + logTraceText);
                    foreach (var ve in eve.ValidationErrors)
                    {
                        LogMessage(null, "CreatePermitEnvelope", ve.PropertyName + ve.ErrorMessage + logTraceText);
                    }
                }

            }

            catch (Exception ex)
            {
                LogMessage(ex, "CreatePermitEnvelope", logTraceText);
            }
        }
        public ATESD_PERMIT_ENVELOPE UpdatePermitEnvelope(ATESD_PERMIT_ENVELOPE objPermitEnvelope)
        {
            ATESD_PERMIT_ENVELOPE dbPermitEnvelope = new ATESD_PERMIT_ENVELOPE();
            try
            {
                logTraceText = $"{logTraceText} -UpdatePermitEnvelope -4";
                using (GPASEntities db = new GPASEntities())
                {
                    
                    dbPermitEnvelope = (from r in db.ATESD_PERMIT_ENVELOPE where r.ENVELOPE_ID == objPermitEnvelope.ENVELOPE_ID select r).FirstOrDefault();
                    dbPermitEnvelope.CREATED_DATE = DateTime.Now;
                    dbPermitEnvelope.LAST_UPDATED_DATE = DateTime.Now;
                    dbPermitEnvelope.CREATED_BY = objPermitEnvelope.CREATED_BY;
                    dbPermitEnvelope.LAST_UPDATED_BY = objPermitEnvelope.LAST_UPDATED_BY;
                    dbPermitEnvelope.ENVELOPE_ID = objPermitEnvelope.ENVELOPE_ID.ToUpper();
                    dbPermitEnvelope.GDOT_PERMIT_NO = objPermitEnvelope.GDOT_PERMIT_NO;
                    dbPermitEnvelope.SCHOOL_NAME = objPermitEnvelope.SCHOOL_NAME;
                    dbPermitEnvelope.SCHOOL_PHONE = objPermitEnvelope.SCHOOL_PHONE;
                    dbPermitEnvelope.GOVT_AUTHORITY = objPermitEnvelope.GOVT_AUTHORITY;
                    dbPermitEnvelope.GOVT_AUTHORITY_PHONE = objPermitEnvelope.GOVT_AUTHORITY_PHONE;
                    dbPermitEnvelope.ADDRESS = objPermitEnvelope.ADDRESS;
                    dbPermitEnvelope.CITY_STATE = objPermitEnvelope.CITY_STATE;
                    dbPermitEnvelope.ZIP_CODE = objPermitEnvelope.ZIP_CODE;
                    dbPermitEnvelope.STATE_HIGHWAY_NUMBER = objPermitEnvelope.STATE_HIGHWAY_NUMBER;
                    dbPermitEnvelope.US_HIGHWAY_NUMBER = objPermitEnvelope.US_HIGHWAY_NUMBER;
                    dbPermitEnvelope.CITY_LIMITS = objPermitEnvelope.CITY_LIMITS;
                    dbPermitEnvelope.COUNTY = objPermitEnvelope.COUNTY;
                    dbPermitEnvelope.PERMIT_REQUEST_DATE = objPermitEnvelope.PERMIT_REQUEST_DATE;
                    dbPermitEnvelope.PERMIT_APPROVAL_DATE = objPermitEnvelope.PERMIT_APPROVAL_DATE;
                    dbPermitEnvelope.GDOT_DISTRICT = objPermitEnvelope.GDOT_DISTRICT;
                    dbPermitEnvelope.GDOT_ST_HIGHWAY_NUMBER = objPermitEnvelope.GDOT_ST_HIGHWAY_NUMBER;
                    dbPermitEnvelope.GDOT_LOCAL_ROAD = objPermitEnvelope.GDOT_LOCAL_ROAD;
                    dbPermitEnvelope.GDOT_MILEPOST_NO = objPermitEnvelope.GDOT_MILEPOST_NO;
                    dbPermitEnvelope.GDOT_COUNTY = objPermitEnvelope.GDOT_COUNTY;
                    dbPermitEnvelope.COLLABORATION_FIELD = objPermitEnvelope.COLLABORATION_FIELD;
                    dbPermitEnvelope.ENVELOPE_STATUS = objPermitEnvelope.ENVELOPE_STATUS;
                    dbPermitEnvelope.PERMIT_CREATE_DATE = objPermitEnvelope.PERMIT_CREATE_DATE;
                    dbPermitEnvelope.INITIAL_WORKFLOW_EMAIL_SUBJECT = objPermitEnvelope.INITIAL_WORKFLOW_EMAIL_SUBJECT;
                    dbPermitEnvelope.VOIDED_BY = objPermitEnvelope.VOIDED_BY;
                    dbPermitEnvelope.VOIDED_REASON = objPermitEnvelope.VOIDED_REASON;
                    db.SaveChanges();
                }
            }
            catch (DbEntityValidationException e)
            {
                foreach (var eve in e.EntityValidationErrors)
                {
                    LogMessage(null, "UpdatePermitEnvelope", eve.Entry.Entity.GetType().Name + eve.Entry.State + logTraceText);
                    foreach (var ve in eve.ValidationErrors)
                    {
                        LogMessage(null, "UpdatePermitEnvelope", ve.PropertyName + ve.ErrorMessage + logTraceText);
                    }
                }

            }
            catch (Exception ex)
            {
                LogMessage(ex, "UpdatePermitEnvelope", logTraceText);
            }
            return dbPermitEnvelope;
        }
        public void CreatePermitRecipient(ATESD_PERMIT_ENVELOP_RECIPIENT objPermitEnvelopeRecipient, string envelopeID)
        {
            try
            {
                logTraceText = $"{logTraceText} -CreatePermitRecipient -5";
                using (GPASEntities db = new GPASEntities())
                {
                    var fkPermitEnvelopeId = db.ATESD_PERMIT_ENVELOPE.Where(x => x.ENVELOPE_ID.ToUpper() == envelopeID.ToUpper()).FirstOrDefault().ATESD_PERMIT_ENVELOPE_ID;

                    ATESD_PERMIT_ENVELOP_RECIPIENT dbPermitEnvelopeRecipient = new ATESD_PERMIT_ENVELOP_RECIPIENT();

                    dbPermitEnvelopeRecipient.ATESD_PERMIT_ENVELOPE_ID = fkPermitEnvelopeId;
                    dbPermitEnvelopeRecipient.ENVELOPE_RECIPIENT_ID = objPermitEnvelopeRecipient.ENVELOPE_RECIPIENT_ID.ToUpper();
                    dbPermitEnvelopeRecipient.ENVELOPE_ID = objPermitEnvelopeRecipient.ENVELOPE_ID.ToUpper();
                    dbPermitEnvelopeRecipient.RECIPIENT_TYPE = objPermitEnvelopeRecipient.RECIPIENT_TYPE;
                    dbPermitEnvelopeRecipient.RECIPIENT_NAME = objPermitEnvelopeRecipient.RECIPIENT_NAME;
                    dbPermitEnvelopeRecipient.RECIPIENT_EMAIL = objPermitEnvelopeRecipient.RECIPIENT_EMAIL;
                    dbPermitEnvelopeRecipient.RECIPIENT_ROLE = GetConfigValue(objPermitEnvelopeRecipient.SIGNING_ORDER);
                    dbPermitEnvelopeRecipient.RECEIVED_DATE = objPermitEnvelopeRecipient.RECEIVED_DATE;
                    dbPermitEnvelopeRecipient.STATUS = objPermitEnvelopeRecipient.STATUS;
                    dbPermitEnvelopeRecipient.SIGNED_DATE = objPermitEnvelopeRecipient.SIGNED_DATE;
                    dbPermitEnvelopeRecipient.DECLINED_DATE = objPermitEnvelopeRecipient.DECLINED_DATE;
                    dbPermitEnvelopeRecipient.DECLINED_REASON = objPermitEnvelopeRecipient.DECLINED_REASON;
                    dbPermitEnvelopeRecipient.SIGNING_ORDER = objPermitEnvelopeRecipient.SIGNING_ORDER;
                    dbPermitEnvelopeRecipient.CREATED_DATE = DateTime.Now;
                    dbPermitEnvelopeRecipient.LAST_UPDATED_DATE = DateTime.Now;
                    dbPermitEnvelopeRecipient.CREATED_BY = objPermitEnvelopeRecipient.CREATED_BY;
                    dbPermitEnvelopeRecipient.LAST_UPDATED_BY = objPermitEnvelopeRecipient.LAST_UPDATED_BY;
                    db.ATESD_PERMIT_ENVELOP_RECIPIENT.Add(dbPermitEnvelopeRecipient);
                    db.SaveChanges();


                }
            }
            catch (DbEntityValidationException e)
            {
                foreach (var eve in e.EntityValidationErrors)
                {
                    LogMessage(null, "UpdatePermitEnvelope", eve.Entry.Entity.GetType().Name + eve.Entry.State + logTraceText);
                    foreach (var ve in eve.ValidationErrors)
                    {
                        LogMessage(null, "UpdatePermitEnvelope", ve.PropertyName + ve.ErrorMessage + logTraceText);
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage(ex, "CreatePermitRecipient", logTraceText);
            }
        }
        public void UpdatePermitEnvelopeRecipient(ATESD_PERMIT_ENVELOP_RECIPIENT objPermitEnvelopeRecipient)
        {
            try
            {
                logTraceText = $"{logTraceText} -UpdatePermitEnvelopeRecipient -5";
                using (GPASEntities db = new GPASEntities())
                {
                    ATESD_PERMIT_ENVELOP_RECIPIENT dbPermitEnvelopeRecipient = new ATESD_PERMIT_ENVELOP_RECIPIENT();
                    dbPermitEnvelopeRecipient = (from r in db.ATESD_PERMIT_ENVELOP_RECIPIENT
                                                 where r.ENVELOPE_ID == objPermitEnvelopeRecipient.ENVELOPE_ID
                                                    && r.ENVELOPE_RECIPIENT_ID.ToUpper() == objPermitEnvelopeRecipient.ENVELOPE_RECIPIENT_ID.ToUpper()
                                                 select r).FirstOrDefault();

                    dbPermitEnvelopeRecipient.ENVELOPE_RECIPIENT_ID = objPermitEnvelopeRecipient.ENVELOPE_RECIPIENT_ID.ToUpper();
                    dbPermitEnvelopeRecipient.ENVELOPE_ID = objPermitEnvelopeRecipient.ENVELOPE_ID.ToUpper();
                    dbPermitEnvelopeRecipient.RECIPIENT_TYPE = objPermitEnvelopeRecipient.RECIPIENT_TYPE;
                    dbPermitEnvelopeRecipient.RECIPIENT_NAME = objPermitEnvelopeRecipient.RECIPIENT_NAME;
                    dbPermitEnvelopeRecipient.RECIPIENT_EMAIL = objPermitEnvelopeRecipient.RECIPIENT_EMAIL;
                    dbPermitEnvelopeRecipient.RECIPIENT_ROLE = GetConfigValue(objPermitEnvelopeRecipient.SIGNING_ORDER);
                    dbPermitEnvelopeRecipient.RECEIVED_DATE = objPermitEnvelopeRecipient.RECEIVED_DATE;
                    dbPermitEnvelopeRecipient.STATUS = objPermitEnvelopeRecipient.STATUS;
                    dbPermitEnvelopeRecipient.SIGNED_DATE = objPermitEnvelopeRecipient.SIGNED_DATE;
                    dbPermitEnvelopeRecipient.DECLINED_DATE = objPermitEnvelopeRecipient.DECLINED_DATE;
                    dbPermitEnvelopeRecipient.DECLINED_REASON = objPermitEnvelopeRecipient.DECLINED_REASON;
                    dbPermitEnvelopeRecipient.SIGNING_ORDER = objPermitEnvelopeRecipient.SIGNING_ORDER;
                    dbPermitEnvelopeRecipient.CREATED_DATE = DateTime.Now;
                    dbPermitEnvelopeRecipient.LAST_UPDATED_DATE = DateTime.Now;
                    dbPermitEnvelopeRecipient.CREATED_BY = objPermitEnvelopeRecipient.CREATED_BY;
                    dbPermitEnvelopeRecipient.LAST_UPDATED_BY = objPermitEnvelopeRecipient.LAST_UPDATED_BY;
                    db.SaveChanges();
                }
            }
            catch (DbEntityValidationException e)
            {
                foreach (var eve in e.EntityValidationErrors)
                {
                    LogMessage(null, "UpdatePermitEnvelopeRecipient", eve.Entry.Entity.GetType().Name + eve.Entry.State + logTraceText);
                    foreach (var ve in eve.ValidationErrors)
                    {
                        LogMessage(null, "UpdatePermitEnvelopeRecipient", ve.PropertyName + ve.ErrorMessage + logTraceText);
                    }
                }

            }

            catch (Exception ex)
            {
                LogMessage(ex, "UpdatePermitEnvelopeRecipient", logTraceText);
            }
        }

        public void InsertXMLFile(string xml)
        {
            try
            {
                using (GPASEntities db = new GPASEntities())
                {
                    ATESD_APPLICATION_XML objApplicationXML = new ATESD_APPLICATION_XML();
                    byte[] XMLBytes = Encoding.ASCII.GetBytes(xml);
                    objApplicationXML.ENVELOPE_ID = envelopeID;
                    objApplicationXML.XML_FILE = XMLBytes;
                    objApplicationXML.CREATED_BY = ATESDCreatedBy;
                    objApplicationXML.LAST_UPDATED_BY = ATESDLastUpdatedBy;
                    objApplicationXML.LAST_UPDATED_DATE = DateTime.Now;
                    objApplicationXML.CREATED_DATE = DateTime.Now;
                    db.ATESD_APPLICATION_XML.Add(objApplicationXML);
                    db.SaveChanges();
                }
            }
            catch (DbEntityValidationException e)
            {
                foreach (var eve in e.EntityValidationErrors)
                {
                    LogMessage(null, "InsertXMLFile", eve.Entry.Entity.GetType().Name + eve.Entry.State + logTraceText);
                    foreach (var ve in eve.ValidationErrors)
                    {
                        LogMessage(null, "InsertXMLFile", ve.PropertyName + ve.ErrorMessage + logTraceText);
                    }
                }

            }
            catch (Exception ex)
            {
                LogMessage(ex, "InsertXMLFile", logTraceText);
            }
        }

        public void UpdateXMLFile(string schoolName, string districtName, string email)
        {
            try
            {
                using (GPASEntities db = new GPASEntities())
                {
                    ATESD_APPLICATION_XML objApplicationXML = new ATESD_APPLICATION_XML();
                    objApplicationXML = db.ATESD_APPLICATION_XML.Where(x => x.ENVELOPE_ID == envelopeID & x.SCHOOL_NAME==null).FirstOrDefault();
                    if (objApplicationXML != null)
                    {
                        objApplicationXML.SCHOOL_NAME = schoolName;
                        objApplicationXML.GDOT_DISTRICT = districtName;
                        objApplicationXML.EMAIL = email;
                        objApplicationXML.LAST_UPDATED_DATE = DateTime.Now;
                    }
                    db.SaveChanges();
                }
            }
            catch (DbEntityValidationException e)
            {
                foreach (var eve in e.EntityValidationErrors)
                {
                    LogMessage(null, "UpdateXMLFile", eve.Entry.Entity.GetType().Name + eve.Entry.State + logTraceText);
                    foreach (var ve in eve.ValidationErrors)
                    {
                        LogMessage(null, "UpdateXMLFile", ve.PropertyName + ve.ErrorMessage + logTraceText);
                    }
                }

            }
            catch (Exception ex)
            {
                LogMessage(ex, "UpdateXMLFile", logTraceText);
            }
        }
        public void LogMessage(Exception ex, string reqMethod, string customMessage = null)
        {
            try
            {
                using (GPASEntities db = new GPASEntities())
                {
                    ATESD_APPLICATION_LOG objApplicationLog = new ATESD_APPLICATION_LOG();
                    if (ex == null)
                    {
                        customMessage = $"{ customMessage}";
                    }
                    else
                    {
                        customMessage = $"{ex.ToString()}-{ customMessage}";
                    }
                    objApplicationLog.MESSAGE = customMessage.Length>3999?customMessage.Substring(0,3999):customMessage;
                    objApplicationLog.SOURCE = ex == null ? string.Empty : ex.Source;
                    objApplicationLog.REQ_METHOD = reqMethod;
                    objApplicationLog.STACK_TRACE = ex == null ? string.Empty : ex.StackTrace;
                    objApplicationLog.CREATED_BY = ATESDCreatedBy;
                    objApplicationLog.LAST_UPDATED_BY = ATESDLastUpdatedBy;
                    objApplicationLog.LAST_UPDATED_DATE = DateTime.Now;
                    objApplicationLog.CREATED_DATE = DateTime.Now;
                    objApplicationLog.ENVELOPE_ID = envelopeID;
                    db.ATESD_APPLICATION_LOG.Add(objApplicationLog);
                    db.SaveChanges();
                    if(ex !=null && reqMethod != "sendLogExceptionEmail-CatchBlock")
                    {
                        sendLogExceptionEmail(ex);
                    }
                }
            }
            catch (DbEntityValidationException e)
            {
                foreach (var eve in e.EntityValidationErrors)
                {
                    LogMessage(null, "LogMessage", eve.Entry.Entity.GetType().Name + eve.Entry.State);
                    foreach (var ve in eve.ValidationErrors)
                    {
                        LogMessage(null, "LogMessage", ve.PropertyName + ve.ErrorMessage);
                    }
                }

            }
            catch (Exception ex1)
            {
                LogMessage(ex1, "LogMessage");
            }
        }
        public void sendEmail(string schoolName, string districtName, string DPEName, string DPEEmail, string subject, string emailBody, string toEmail, string envelopeID,string DPEPhoneNumber)
        {
            logTraceText = $"{logTraceText}-schoolName-{schoolName}-districtName-{districtName}-DPEName-{DPEName}-DPEEmail-{DPEEmail}-subject-{subject}-toEmail-{toEmail}-envelopeID-{envelopeID}";
            try
            {
                SmtpClient client = new SmtpClient();
                var objEmail = new System.Net.Mail.MailMessage();
                objEmail.From = new MailAddress(GetConfigValue("FromEmail"));
                objEmail.To.Add(new MailAddress(toEmail));
                objEmail.Body = emailBody.Replace("[SchoolName]", schoolName).Replace("[DistrictName]", districtName).Replace("[DistrictDPE]", DPEName).Replace("[DPEGroupEmail]", DPEEmail).Replace("[DPEPhoneNumber]", DPEPhoneNumber);
                objEmail.Subject = subject.Replace("[SchoolName]", schoolName);
                objEmail.IsBodyHtml = true;
                client.Send(objEmail);
                LogMessage(null, "sendEmail", logTraceText);
                using (GPASEntities db = new GPASEntities())
                {
                    ATESD_PERMIT_ENVELOPE objEnvelope = new ATESD_PERMIT_ENVELOPE();
                    objEnvelope = db.ATESD_PERMIT_ENVELOPE.Where(x => x.ENVELOPE_ID.ToUpper() == envelopeID.ToUpper()).FirstOrDefault();
                    objEnvelope.IS_INITAL_WORKFLOW_EMAIL_SENT = "Y";
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                LogMessage(ex, "sendEmail", logTraceText);
            }
        }
        public void sendLogExceptionEmail(Exception ex)
        {
            try
            {
                SmtpClient client = new SmtpClient();
                var objEmail = new System.Net.Mail.MailMessage();
                objEmail.From = new MailAddress(GetConfigValue("FromEmail"));
                objEmail.To.Add(new MailAddress(GetConfigValue("ToEmailForException")));
                string message = ex.ToString();
                //string message = ex.ToString().Length > 3999 ? ex.ToString().Substring(0, 3999) : ex.ToString();
                objEmail.Body = $"{GetConfigValue("ATESDExceptionEmailBody").Replace("[message]",message)}";  
                objEmail.Subject = GetConfigValue("ATESDExceptionEmailSubject");
                objEmail.IsBodyHtml = true;
                client.Send(objEmail);
                LogMessage(null, "sendLogExceptionEmail", logTraceText);
                
            }
            catch (Exception ex1)
            {
                LogMessage(ex1, "sendLogExceptionEmail-CatchBlock", logTraceText);
            }
        }
    }

}