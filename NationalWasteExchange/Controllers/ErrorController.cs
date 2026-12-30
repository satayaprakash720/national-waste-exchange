using System.Web.Mvc;

namespace NationalWasteExchange.Controllers
{
    public class ErrorController : Controller
    {
        // GET: Error (server error - 500)
        public ActionResult Index()
        {
            Response.TrySkipIisCustomErrors = true;
            Response.StatusCode = 500;
            return View();
        }

        // GET: Error/NotFound (404)
        public ActionResult NotFound()
        {
            Response.TrySkipIisCustomErrors = true;
            Response.StatusCode = 404;
            return View();
        }

        // GET: Error/Forbidden (403)
        public ActionResult Forbidden()
        {
            Response.TrySkipIisCustomErrors = true;
            Response.StatusCode = 403;
            return View();
        }
    }
}