using GDOTDSListener.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace GDOTDSListener.Controllers
{
    public class TestController : Controller
    {
        //
        // GET: /Test/

        public ActionResult Index()
        {
            return View();
        }

        public ActionResult Mail()
        {
            Request objRequest = new Request();
            objRequest.sendEmail("env", "xml", "url","ProcessedEmailSubject",string.Empty);
            return View();
        }

    }
}
