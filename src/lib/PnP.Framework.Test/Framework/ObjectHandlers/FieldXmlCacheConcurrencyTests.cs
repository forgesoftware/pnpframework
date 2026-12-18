using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SharePoint.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PnP.Framework.Provisioning.Model;
using PnP.Framework.Provisioning.ObjectHandlers;
using PnP.Framework.Provisioning.ObjectHandlers.TokenDefinitions;
using Field = PnP.Framework.Provisioning.Model.Field;

namespace PnP.Framework.Test.Framework.ObjectHandlers
{
    // Offline: several applies in one process read field schemas at once (pnp/pnpframework#1257).
    [TestClass]
    public class FieldXmlCacheConcurrencyTests
    {
        private static readonly MethodInfo GetFieldId = typeof(FieldAndListProvisioningStepHelper)
            .GetMethod("GetFieldId", BindingFlags.Static | BindingFlags.NonPublic);

        private static TokenParser OfflineParser() => (TokenParser)typeof(TokenParser)
            .GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(Web), typeof(List<TokenDefinition>) }, null)
            .Invoke(new object[] { null, new List<TokenDefinition>() });

        [TestMethod]
        [Timeout(120000)]
        public void ConcurrentAppliesReadEveryFieldIdCorrectly()
        {
            const int rounds = 30, applies = 10, fieldsPerApply = 30;
            var failures = new List<string>();

            for (var round = 0; round < rounds; round++)
            {
                var start = new Barrier(applies);
                var work = Enumerable.Range(0, applies).Select(_ => Task.Factory.StartNew(() =>
                {
                    var parser = OfflineParser();
                    var fields = Enumerable.Range(0, fieldsPerApply).Select(_ => Guid.NewGuid())
                        .Select(id => (id, field: new Field { SchemaXml = $"<Field ID=\"{{{id}}}\" Type=\"Text\" Name=\"F{id:N}\" />" }))
                        .ToList();
                    start.SignalAndWait();
                    foreach (var (id, field) in fields)
                    {
                        var read = (Guid)GetFieldId.Invoke(null, new object[] { field, parser });
                        if (read != id)
                        {
                            throw new InvalidOperationException($"Read {read} for field {id}.");
                        }
                    }
                }, TaskCreationOptions.LongRunning)).ToArray();

                try
                {
                    Task.WaitAll(work);
                }
                catch (AggregateException e)
                {
                    failures.Add($"Round {round}: {e.Flatten().InnerExceptions.First().GetBaseException().Message}");
                }
            }

            Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures.Take(5)));
        }
    }
}
