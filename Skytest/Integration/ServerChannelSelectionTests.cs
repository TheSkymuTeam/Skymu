using System.Reflection;
using System.Threading.Tasks;
using Skymu.ViewModels;
using Xunit;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skytest.Integration
{
    public class ServerChannelSelectionTests
    {
        [Fact]
        public async Task StubServerChannel_LoadsMessages()
        {
            StubApp.Ensure();
            using var temp = new TempDatabase();
            var vm = new MainViewModel();
            typeof(MainViewModel)
                .GetField("_database", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(vm, temp.Db);

            vm.SelectedConversation = new ServerChannel(
                "channel1",
                "2132/1",
                "2132",
                0,
                ChannelType.Standard
            );

            await vm.SetConversation();

            Assert.NotEmpty(vm.ActiveConversation);
        }
    }
}
