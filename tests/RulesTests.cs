using Xunit;
public class RulesTests {
 [Theory][InlineData(Stage.Pending,true,false,true)][InlineData(Stage.Assigned,true,false,true)][InlineData(Stage.Assigned,false,false,false)][InlineData(Stage.Pending,true,true,false)][InlineData(Stage.InTransit,true,false,false)][InlineData(Stage.Delivered,true,false,false)]
 public void Assignment(Stage stage,bool available,bool busy,bool allowed)=>Assert.Equal(allowed,Rules.AssignmentError(stage,available,busy)==null);
 [Theory][InlineData(Stage.Assigned,Stage.InTransit,true,true)][InlineData(Stage.Assigned,Stage.InTransit,false,false)][InlineData(Stage.InTransit,Stage.Delivered,false,true)][InlineData(Stage.Pending,Stage.Delivered,true,false)][InlineData(Stage.Delivered,Stage.Assigned,true,false)]
 public void Transition(Stage from,Stage to,bool available,bool allowed)=>Assert.Equal(allowed,Rules.CanTransition(from,to,available));
}
