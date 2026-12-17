using System;
using System.Collections.Generic;
using TabTabGo.WebStream.Builders;

namespace TabTabGo.WebStream.Notification.Builders
{
    internal abstract class NotificationBuilderService
    {
        internal abstract object Get(IServiceProvider serviceProvider);
        internal abstract Type GetTypeToRegest();
    }
    internal class NotificationBuilderService<T, Imp> : NotificationBuilderService where Imp:T
    {
        internal Func<IServiceProvider, Imp> Function = null!; // justified: always set by the object initializer in RegisteService
        internal override object Get(IServiceProvider serviceProvider)
        {
            // justified: the registered factory returns a service instance, never null
            return Function(serviceProvider)!;
        }
        internal override Type GetTypeToRegest() { return typeof(T); }
    }
    public class NotificationBuilder
    {

        Action<WebStreamBuilder>? _webStreamBuilderAction; 
        private readonly List<NotificationBuilderService> services = new List<NotificationBuilderService>(); 
        internal List<NotificationBuilderService> GetRegistedServices()
        {
            return services;
        } 
        public NotificationBuilder RegisteService<T, Implement>(Func<IServiceProvider,Implement> func) where Implement : T
        {
            services.Add(new NotificationBuilderService<T, Implement> { Function = func });
            return this;
        } 
        public NotificationBuilder SetupWebStream(Action<WebStreamBuilder> action)
        {
            _webStreamBuilderAction = action;
            return this;
        } 
        public WebStreamBuilder BuildWebStreamBuilder()
        {
            var webStreamBuilder = new WebStreamBuilder();
            // justified: legacy builder, WS-05 failure when SetupWebStream was not called
            _webStreamBuilderAction!(webStreamBuilder);
            return webStreamBuilder;
        }
        public Action<WebStreamBuilder> GetWebStreamBuilderAction()
        {
            // justified: legacy builder, WS-05 failure when SetupWebStream was not called
            return _webStreamBuilderAction!;
        }
    }
}
