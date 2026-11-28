using NUnit.Framework;
using Refraction.Logic;

namespace Refraction.Tests
{
    public sealed class 敌人账本Test
    {
        [Test]
        public void 记账_同一只记两次也只算一次()
        {
            EnemyBook book = new();

            book.MarkDead("Level_1|敌人/E_First");
            book.MarkDead("Level_1|敌人/E_First");

            Assert.IsTrue(book.IsDead("Level_1|敌人/E_First"));
        }

        [Test]
        public void 查账_空键一律算活()
        {
            EnemyBook book = new();

            book.MarkDead(string.Empty);
            book.MarkDead(null);

            Assert.IsFalse(book.IsDead(string.Empty), "空键不是一只敌人，不许命中");
            Assert.IsFalse(book.IsDead(null), "null 来自运行时生成的对象，同样不许命中");
        }

        [Test]
        public void 清空_整本清不分关卡()
        {
            EnemyBook book = new();

            book.MarkDead("Level_1|敌人/E_First");
            book.MarkDead("Level_2|敌人/Warrior");

            book.Clear();

            Assert.IsFalse(book.IsDead("Level_1|敌人/E_First"), "存档 / 复活是全进度回退，别的关也一起复活");
            Assert.IsFalse(book.IsDead("Level_2|敌人/Warrior"));
        }
    }
}
