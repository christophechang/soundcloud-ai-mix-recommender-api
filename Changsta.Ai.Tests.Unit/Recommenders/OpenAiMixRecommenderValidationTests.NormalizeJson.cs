using Changsta.Ai.Infrastructure.Services.Ai.Recommenders;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Recommenders
{
    public sealed partial class OpenAiMixRecommenderValidationTests
    {
        [Test]
        public void NormalizeAiJson_PlainJson_ReturnsUnchanged()
        {
            const string json = """{ "results": [], "clarifyingQuestion": null }""";

            var result = AiRecommendationResponseValidator.NormalizeAiJson(json);

            Assert.That(result, Is.EqualTo(json));
        }

        [Test]
        public void NormalizeAiJson_MarkdownFences_StripsThemOut()
        {
            const string fenced = "```json\n{ \"results\": [], \"clarifyingQuestion\": null }\n```";

            var result = AiRecommendationResponseValidator.NormalizeAiJson(fenced);

            Assert.That(result, Is.EqualTo("""{ "results": [], "clarifyingQuestion": null }"""));
        }

        [Test]
        public void NormalizeAiJson_BomPrefix_StripsIt()
        {
            var withBom = "\uFEFF{ \"results\": [], \"clarifyingQuestion\": null }";

            var result = AiRecommendationResponseValidator.NormalizeAiJson(withBom);

            Assert.That(result, Is.EqualTo("""{ "results": [], "clarifyingQuestion": null }"""));
        }

        [Test]
        public void NormalizeAiJson_EmptyString_ReturnsEmpty()
        {
            var result = AiRecommendationResponseValidator.NormalizeAiJson(string.Empty);

            Assert.That(result, Is.Empty);
        }
    }
}
