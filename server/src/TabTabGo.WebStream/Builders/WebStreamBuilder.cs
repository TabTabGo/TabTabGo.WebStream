using System;
using System.Collections.Generic;
using TabTabGo.WebStream.Builders.ConnectionMangerBuilders;
using TabTabGo.WebStream.Builders.EventHandlerBuilders;
using TabTabGo.WebStream.Builders.PushEventBuilders;
using TabTabGo.WebStream.Builders.UserConnectionsBuilders;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.Services.EventHandlersServices;

namespace TabTabGo.WebStream.Builders
{
    internal abstract class WebStreamBuilderService
    {
        internal abstract object Get(IServiceProvider serviceProvider);
        internal abstract Type GetTypeToRegest();
    }
    internal class WebStreamBuilderService<T, Imp> : WebStreamBuilderService where Imp:T
    {
        internal Func<IServiceProvider, Imp> Function = null!; // justified: always set by the object initializer in RegisteService
        internal override object Get(IServiceProvider serviceProvider)
        {
            // justified: the registered factory returns a service instance, never null
            return Function(serviceProvider)!;
        }
        internal override Type GetTypeToRegest() { return typeof(T); }
    }
    public class WebStreamBuilder
    {

        Action<EventHandlerBuilder>? _eventHandlerBuilder;
        Action<PushEventBuilders.PushEventBuilder>? _pushEventBuilder;
        Action<ConnectionManagerBuilder>? _connectionManagerBuilder;

        private readonly List<Type> _eventHandlerTypes = new List<Type>();
        private readonly List<WebStreamBuilderService> services = new List<WebStreamBuilderService>();

        internal List<Type> GetRegistedEventHandlers()
        {
            return _eventHandlerTypes;
        }
        internal List<WebStreamBuilderService> GetRegistedServices()
        {
            return services;
        }
        public WebStreamBuilder RegisteEventHandler<T>() where T : IReceiveEvent
        {
            _eventHandlerTypes.Add(typeof(T));
            return this;
        }
        public WebStreamBuilder RegisteService<T, Implement>(Func<IServiceProvider,Implement> func) where Implement : T
        {
            services.Add(new WebStreamBuilderService<T, Implement> { Function = func });
            return this;
        }
        public WebStreamBuilder SetupEventHandlers(Action<EventHandlerBuilder> action)
        {
            _eventHandlerBuilder = action;
            return this;
        }
        public WebStreamBuilder SetupIPushEvent(Action<PushEventBuilder> action)
        {
            _pushEventBuilder = action;
            return this;
        }
        public WebStreamBuilder SetupIConnectionManager(Action<ConnectionManagerBuilder> action)
        {
            _connectionManagerBuilder = action;
            return this;
        }
        public IReceiveEvent BuildEventHandler(IServiceProvider provider)
        {
            var eventHandlerBuilder = new EventHandlerBuilder();
            // justified: legacy builder, WS-05 failure when Setup* was not called
            _eventHandlerBuilder!(eventHandlerBuilder);
            var eventHandler = eventHandlerBuilder.Build(provider);
            return eventHandler ?? new NullReceiveEvent();
        }
        public IPushEvent BuildIPushEvent(IServiceProvider serviceProvider)
        {
            var pushBuilder = new PushEventBuilder();
            // justified: legacy builder, WS-05
            _pushEventBuilder!(pushBuilder);
            return pushBuilder.Build(serviceProvider);
        }
        public IConnectionManager BuildIConnectionManager(IServiceProvider serviceProvider)
        {
            var connectionManagerBuilder = new ConnectionManagerBuilder();
            // justified: legacy builder, WS-05
            _connectionManagerBuilder!(connectionManagerBuilder);
            return connectionManagerBuilder.Build(serviceProvider);
        }
    }
}
