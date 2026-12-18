using Windows.ApplicationModel.Activation;

namespace Aprint.Tests.Application;

public class SingleInstanceActivationTests
{
    [Theory]
    [InlineData(ActivationKind.ToastNotification, false)]
    [InlineData(ActivationKind.Launch, true)]
    [InlineData(null, true)]
    public void AlreadyRunningMessageDependsOnActivationKind(ActivationKind? activationKind, bool expected)
    {
        Assert.Equal(expected, Program.ShouldShowAlreadyRunningMessage(activationKind));
    }

    [Fact]
    public void ActivationArgumentsCanBeReadWithoutPackageIdentity()
    {
        Assert.Null(Program.GetActivationKind());
    }
}