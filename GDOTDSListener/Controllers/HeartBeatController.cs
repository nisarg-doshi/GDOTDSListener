using GDOTDSListener.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace GDOTDSListener.Controllers
{
    public class HeartBeatController : Controller
    {
        //
        // GET: /HeartBeat/

        public JsonResult Index()
        {
            string result = "There is a problem with DocuSigner or no config data."; ;
            try
            {
                using (GPASEntities db = new GPASEntities())
                {
                    if (db.ATESD_APPLICATION_CONFIG.Select(x => x.ATESD_APPLICATION_CONFIG_ID).ToList().Count() > 0)
                    {
                        result = "DocuSigner is up and connected with oracle";
                    }
                }
            }
            catch (Exception ex)
            {
                return Json(ex.ToString().Length > 3999 ? ex.ToString().Substring(0, 3999) : ex.ToString(), JsonRequestBehavior.AllowGet);
            }
            return Json(result, JsonRequestBehavior.AllowGet);
        }

    }
}
