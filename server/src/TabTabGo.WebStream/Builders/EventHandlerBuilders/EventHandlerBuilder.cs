using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using TabTabGo.WebStream.Services.Contract;
using TabTabGo.WebStream.Services.EventHandlersServices;

namespace TabTabGo.WebStream.Builders.EventHandlerBuilders
{
    public class EventHandlerBuilder
    {
        Func<IServiceProvider, IReceiveEvent>? Object = null;
        public EventHandlerBuilder IgnoreAllEvents()
        {
            var nullresult = new NullReceiveEvent();
            Object = (s) => nullresult;
            return this;
        }
        /// <summary>
        /// use same object
        /// </summary>
        /// <param name="handler"></param>
        /// <returns></returns>
        public EventHandlerBuilder UseEventHandler(IReceiveEvent handler)
        {
            if (Object != null) throw new Exception("Please set up this handler Once");
            Object = (s) => handler;
            return this;
        }
        /// <summary>
        /// build object on each call
        /// </summary>
        /// <param name="handler"></param>
        /// <returns></returns>
        public EventHandlerBuilder UseEventHandler(Func<IServiceProvider, IReceiveEvent> action)
        {
            if (Object != null) throw new Exception("Please set up this handler Once");
            Object = action;
            return this;
        }
        public EventHandlerBuilder UseEventHandler<T>() where T : IReceiveEvent
        {
            if (Object != null) throw new Exception("Please set up this handler Once");
            Object = s => s.GetRequiredService<T>();
            return this;
        }
        public EventHandlerBuilder UseFirstPassHandler(Action<FirstPassEventHandlerBuilder> action)
        {
            if (Object != null) throw new Exception("Please set up this handler Once");

            Object = (s) =>
            {
                FirstPassEventHandlerBuilder builder = new FirstPassEventHandlerBuilder();
                action(builder);
                return builder.Build(s);
            };
            return this;
        }

        public EventHandlerBuilder UseAllPassedHandlers(Action<AllPassEventHandlersBuilder> action)
        {
            if (Object != null) throw new Exception("Please set up this handler Once");

            Object = (s) =>
            {
                AllPassEventHandlersBuilder builder = new AllPassEventHandlersBuilder();
                action(builder);
                return builder.Build(s);
            };
            return this;
        }

        public EventHandlerBuilder UseEventHandlers(Action<EventHandlerListBuilders> action)
        {
            if (Object != null) throw new Exception("Please set up this handler Once");
            Object = (s) =>
            {
                EventHandlerListBuilders builder = new EventHandlerListBuilders();
                action(builder);
                return builder.Build(s);
            };
            return this;
        }
        bool logEnabled = false;


        /// <summary>
        /// log message of the this configured handler
        /// </summary> 
        public EventHandlerBuilder LogAllRecevedMessages()
        {
            if (Object == null) throw new Exception("please set up this handler before enable logging");
            if (!logEnabled)
            {
                logEnabled = true;
                var oldEvent = Object;
                Object = (s) =>
                {
                    EventHandlerListBuilders builder = new EventHandlerListBuilders();
                    builder.AddEventHandler(x => x.UseEventHandler(t => new LogRecevedEvents(t.GetRequiredService<ILogger<IReceiveEvent>>())));
                    builder.AddEventHandler(x => x.UseEventHandler(t => oldEvent(t)));
                    return builder.Build(s);
                };
            }
            return this;
        }


        public IReceiveEvent Build(IServiceProvider serviceProvider)
        {
            // justified: legacy builder, a missing handler is the WS-05 failure the new builder removes
            return Object!(serviceProvider);
        }
    }
}
