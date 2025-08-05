using System;
using System.Xml.Serialization;
using System.Collections.Generic;

namespace GDOTDSListener.Models
{
    public class DocuSignDelegation
    {

    }
    [XmlRoot(ElementName = "carbonCopy", Namespace = "http://www.docusign.com/restapi")]
    public class CarbonCopy
    {
        [XmlElement(ElementName = "deliveredDateTime", Namespace = "http://www.docusign.com/restapi")]
        public string DeliveredDateTime { get; set; }
        [XmlElement(ElementName = "note", Namespace = "http://www.docusign.com/restapi")]
        public string Note { get; set; }
        [XmlElement(ElementName = "recipientId", Namespace = "http://www.docusign.com/restapi")]
        public string RecipientId { get; set; }
        [XmlElement(ElementName = "recipientIdGuid", Namespace = "http://www.docusign.com/restapi")]
        public string RecipientIdGuid { get; set; }
        [XmlElement(ElementName = "requireIdLookup", Namespace = "http://www.docusign.com/restapi")]
        public string RequireIdLookup { get; set; }
        [XmlElement(ElementName = "routingOrder", Namespace = "http://www.docusign.com/restapi")]
        public string RoutingOrder { get; set; }
        [XmlElement(ElementName = "status", Namespace = "http://www.docusign.com/restapi")]
        public string Status { get; set; }
        [XmlElement(ElementName = "userId", Namespace = "http://www.docusign.com/restapi")]
        public string UserId { get; set; }
        [XmlElement(ElementName = "email", Namespace = "http://www.docusign.com/restapi")]
        public string Email { get; set; }
        [XmlElement(ElementName = "name", Namespace = "http://www.docusign.com/restapi")]
        public string Name { get; set; }
    }

    [XmlRoot(ElementName = "carbonCopies", Namespace = "http://www.docusign.com/restapi")]
    public class CarbonCopies
    {
        [XmlElement(ElementName = "carbonCopy", Namespace = "http://www.docusign.com/restapi")]
        public CarbonCopy CarbonCopy { get; set; }
    }

    [XmlRoot(ElementName = "signer", Namespace = "http://www.docusign.com/restapi")]
    public class Signer
    {
        [XmlElement(ElementName = "note", Namespace = "http://www.docusign.com/restapi")]
        public string Note { get; set; }
        [XmlElement(ElementName = "recipientId", Namespace = "http://www.docusign.com/restapi")]
        public string RecipientId { get; set; }
        [XmlElement(ElementName = "recipientIdGuid", Namespace = "http://www.docusign.com/restapi")]
        public string RecipientIdGuid { get; set; }
        [XmlElement(ElementName = "requireIdLookup", Namespace = "http://www.docusign.com/restapi")]
        public string RequireIdLookup { get; set; }
        [XmlElement(ElementName = "routingOrder", Namespace = "http://www.docusign.com/restapi")]
        public string RoutingOrder { get; set; }
        [XmlElement(ElementName = "status", Namespace = "http://www.docusign.com/restapi")]
        public string Status { get; set; }
        [XmlElement(ElementName = "userId", Namespace = "http://www.docusign.com/restapi")]
        public string UserId { get; set; }
        [XmlElement(ElementName = "email", Namespace = "http://www.docusign.com/restapi")]
        public string Email { get; set; }
        [XmlElement(ElementName = "name", Namespace = "http://www.docusign.com/restapi")]
        public string Name { get; set; }
        [XmlElement(ElementName = "isBulkRecipient", Namespace = "http://www.docusign.com/restapi")]
        public string IsBulkRecipient { get; set; }
        [XmlElement(ElementName = "recipientSuppliesTabs", Namespace = "http://www.docusign.com/restapi")]
        public string RecipientSuppliesTabs { get; set; }
        [XmlElement(ElementName = "clientUserId", Namespace = "http://www.docusign.com/restapi")]
        public string ClientUserId { get; set; }
        [XmlElement(ElementName = "roleName", Namespace = "http://www.docusign.com/restapi")]
        public string RoleName { get; set; }
    }

    [XmlRoot(ElementName = "signers", Namespace = "http://www.docusign.com/restapi")]
    public class Signers
    {
        [XmlElement(ElementName = "signer", Namespace = "http://www.docusign.com/restapi")]
        public List<Signer> Signer { get; set; }
    }

    [XmlRoot(ElementName = "recipients", Namespace = "http://www.docusign.com/restapi")]
    public class Recipients
    {
        [XmlElement(ElementName = "agents", Namespace = "http://www.docusign.com/restapi")]
        public string Agents { get; set; }
        [XmlElement(ElementName = "carbonCopies", Namespace = "http://www.docusign.com/restapi")]
        public CarbonCopies CarbonCopies { get; set; }
        [XmlElement(ElementName = "certifiedDeliveries", Namespace = "http://www.docusign.com/restapi")]
        public string CertifiedDeliveries { get; set; }
        [XmlElement(ElementName = "currentRoutingOrder", Namespace = "http://www.docusign.com/restapi")]
        public string CurrentRoutingOrder { get; set; }
        [XmlElement(ElementName = "editors", Namespace = "http://www.docusign.com/restapi")]
        public string Editors { get; set; }
        [XmlElement(ElementName = "inPersonSigners", Namespace = "http://www.docusign.com/restapi")]
        public string InPersonSigners { get; set; }
        [XmlElement(ElementName = "intermediaries", Namespace = "http://www.docusign.com/restapi")]
        public string Intermediaries { get; set; }
        [XmlElement(ElementName = "recipientCount", Namespace = "http://www.docusign.com/restapi")]
        public string RecipientCount { get; set; }
        [XmlElement(ElementName = "signers", Namespace = "http://www.docusign.com/restapi")]
        public Signers Signers { get; set; }
        [XmlAttribute(AttributeName = "xmlns")]
        public string Xmlns { get; set; }
        [XmlAttribute(AttributeName = "i", Namespace = "http://www.w3.org/2000/xmlns/")]
        public string I { get; set; }
    }
}